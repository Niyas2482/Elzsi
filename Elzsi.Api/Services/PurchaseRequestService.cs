using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class PurchaseRequestService : IPurchaseRequestService
{
    private readonly IProcurementRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;
    private readonly INumberSequenceService _numbers;

    public PurchaseRequestService(IProcurementRepository repo, ICurrentUser user, IProjectAccessService access,
        IAuditService audit, IPermissionChecker perms, INumberSequenceService numbers)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
        _numbers = numbers;
    }

    private sealed record Caps(bool Request, bool Manage, bool Approve);

    private async Task<Caps> GetCapsAsync(CancellationToken ct) => new(
        await _perms.HasAsync(Permissions.PurchasingRequest, ct),
        await _perms.HasAsync(Permissions.PurchasingManage, ct),
        await _perms.HasAsync(Permissions.PurchasingApprove, ct));

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void Decorate(PurchaseRequestDto r, Caps caps)
    {
        r.IsMine = r.CreatedById == _user.UserId;
        var open = !r.ProjectCompleted;
        var draft = r.Status == PurchaseRequestStatus.Draft;

        r.CanEdit = caps.Request && r.IsMine && draft && open;
        r.CanSubmit = r.CanEdit;
        r.CanDiscard = caps.Request && r.IsMine && draft;
        r.CanReopen = caps.Request && r.IsMine && r.Status == PurchaseRequestStatus.Rejected && open;
        r.CanDecide = caps.Approve && r.Status == PurchaseRequestStatus.Submitted && open;
        r.CanCancel = (r.Status == PurchaseRequestStatus.Submitted && ((caps.Request && r.IsMine) || caps.Approve))
                      || (r.Status == PurchaseRequestStatus.Approved && caps.Approve);
        r.CanQuote = caps.Manage && r.Status == PurchaseRequestStatus.Approved && open;
    }

    // ---------- read ----------

    public async Task<PagedResult<PurchaseRequestDto>> ListAsync(PurchaseRequestListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);   // 404 if this project is not yours

        var page = await _repo.SearchRequestsAsync(_access.Scope(), q, ct);
        var caps = await GetCapsAsync(ct);
        foreach (var r in page.Items) Decorate(r, caps);
        return page;
    }

    public async Task<PurchaseRequestDto> GetAsync(long id, CancellationToken ct)
    {
        var dto = await _repo.GetRequestDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Purchase request not found.");
        Decorate(dto, await GetCapsAsync(ct));
        return dto;
    }

    // ---------- create / edit ----------

    public async Task<PurchaseRequestDto> CreateAsync(CreatePurchaseRequestDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Request) throw new ForbiddenException();

        var orgId = _user.OrganizationId;
        var project = await _access.GetProjectAsync(dto.ProjectId, track: false, ct);   // 404 if not allowed
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("Requests cannot be added to a completed project.");

        var materials = await CheckLinesAsync(dto.Lines, ct);
        var number = await _numbers.NextAsync(orgId, "PR", ct);   // saved straight away, before the request is added

        var request = new PurchaseRequest
        {
            OrganizationId = orgId,
            PrNumber = $"PR-{number:D6}",
            ProjectId = project.Id,
            RequiredByDate = dto.RequiredByDate,
            Priority = dto.Priority,
            Notes = Clean(dto.Notes),
            Status = PurchaseRequestStatus.Draft,
            CreatedBy = _user.UserId,
            Lines = dto.Lines.Select(l => new PurchaseRequestLine
            {
                OrganizationId = orgId,
                MaterialId = l.MaterialId,
                UnitId = materials[l.MaterialId].UnitId,
                Quantity = l.Quantity,
                Note = Clean(l.Note)
            }).ToList()
        };

        _repo.AddRequest(request);
        await _repo.SaveAsync(ct);

        _audit.Record("PurchaseRequestCreated", "PurchaseRequest", request.Id, null, Snapshot(request));
        await _repo.SaveAsync(ct);
        return await GetAsync(request.Id, ct);
    }

    public async Task<PurchaseRequestDto> UpdateAsync(long id, UpdatePurchaseRequestDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Request) throw new ForbiddenException();

        var request = await LoadOwnDraftAsync(id, ct);
        var materials = await CheckLinesAsync(dto.Lines, ct);
        var old = Snapshot(request);

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(request, dto.RowVersion);

        request.RequiredByDate = dto.RequiredByDate;
        request.Priority = dto.Priority;
        request.Notes = Clean(dto.Notes);
        request.UpdatedAt = DateTime.UtcNow;
        request.UpdatedBy = _user.UserId;

        // Change the lines in place (keeps their ids): update the ones that stay, remove the others, add the new ones.
        var incoming = dto.Lines.ToDictionary(l => l.MaterialId);
        foreach (var existing in request.Lines.ToList())
        {
            if (incoming.TryGetValue(existing.MaterialId, out var l))
            {
                existing.Quantity = l.Quantity;
                existing.Note = Clean(l.Note);
                existing.UnitId = materials[existing.MaterialId].UnitId;
                incoming.Remove(existing.MaterialId);
            }
            else
            {
                _repo.RemoveRequestLine(existing);
            }
        }
        foreach (var l in incoming.Values)
            request.Lines.Add(new PurchaseRequestLine
            {
                OrganizationId = request.OrganizationId,
                MaterialId = l.MaterialId,
                UnitId = materials[l.MaterialId].UnitId,
                Quantity = l.Quantity,
                Note = Clean(l.Note)
            });

        _audit.Record("PurchaseRequestUpdated", "PurchaseRequest", id, old, Snapshot(request));
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------- the approval cycle ----------

    public async Task<PurchaseRequestDto> SubmitAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Request) throw new ForbiddenException();

        var request = await LoadOwnDraftAsync(id, ct);
        if (request.Lines.Count == 0) throw new BusinessRuleException("Add at least one material before submitting.");
        if (request.RequiredByDate < IndiaTime.Today)
            throw new BusinessRuleException("The required-by date has passed. Edit the request and choose a new date first.");

        var now = DateTime.UtcNow;
        request.Status = PurchaseRequestStatus.Submitted;
        request.SubmittedAt = now;
        request.UpdatedAt = now;
        request.UpdatedBy = _user.UserId;

        _audit.Record("PurchaseRequestSubmitted", "PurchaseRequest", id, null, new { request.PrNumber });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<PurchaseRequestDto> ApproveAsync(long id, DecidePurchaseRequestDto dto, CancellationToken ct)
    {
        var request = await LoadSubmittedForDecisionAsync(id, ct);
        var now = DateTime.UtcNow;

        request.Status = PurchaseRequestStatus.Approved;
        request.DecidedBy = _user.UserId;
        request.DecidedAt = now;
        request.DecisionNote = Clean(dto.Note);
        request.UpdatedAt = now;
        request.UpdatedBy = _user.UserId;

        _audit.Record("PurchaseRequestApproved", "PurchaseRequest", id, null, new { request.PrNumber, Note = request.DecisionNote });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<PurchaseRequestDto> RejectAsync(long id, RejectPurchaseRequestDto dto, CancellationToken ct)
    {
        var request = await LoadSubmittedForDecisionAsync(id, ct);
        var now = DateTime.UtcNow;

        request.Status = PurchaseRequestStatus.Rejected;
        request.DecidedBy = _user.UserId;
        request.DecidedAt = now;
        request.DecisionNote = dto.Note.Trim();
        request.UpdatedAt = now;
        request.UpdatedBy = _user.UserId;

        _audit.Record("PurchaseRequestRejected", "PurchaseRequest", id, null, new { request.PrNumber, Note = request.DecisionNote });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    // After a rejection the author can fix the request and send it again.
    public async Task<PurchaseRequestDto> ReopenAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Request) throw new ForbiddenException();

        var request = await LoadAsync(id, withLines: false, ct);
        if (request.CreatedBy != _user.UserId) throw new ForbiddenException("Only the author can reopen this request.");
        if (request.Status != PurchaseRequestStatus.Rejected)
            throw new BusinessRuleException($"Only a rejected request can be reopened. This one is {request.Status}.");
        await EnsureProjectOpenAsync(request.ProjectId, ct);

        var oldNote = request.DecisionNote;
        request.Status = PurchaseRequestStatus.Draft;
        request.SubmittedAt = null;
        request.DecidedBy = null;
        request.DecidedAt = null;
        request.DecisionNote = null;
        request.UpdatedAt = DateTime.UtcNow;
        request.UpdatedBy = _user.UserId;

        _audit.Record("PurchaseRequestReopened", "PurchaseRequest", id, new { RejectionNote = oldNote }, null);
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<PurchaseRequestDto> CancelAsync(long id, CancelPurchaseRequestDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        var request = await LoadAsync(id, withLines: false, ct);
        var isAuthor = request.CreatedBy == _user.UserId;

        var allowed = (request.Status == PurchaseRequestStatus.Submitted && ((caps.Request && isAuthor) || caps.Approve))
                      || (request.Status == PurchaseRequestStatus.Approved && caps.Approve);
        if (!allowed)
        {
            if (request.Status == PurchaseRequestStatus.Draft)
                throw new BusinessRuleException("A draft is discarded, not cancelled.");
            if (request.Status is PurchaseRequestStatus.Submitted or PurchaseRequestStatus.Approved)
                throw new ForbiddenException("You cannot cancel this request.");
            throw new BusinessRuleException($"A {request.Status} request cannot be cancelled.");
        }

        var now = DateTime.UtcNow;
        request.Status = PurchaseRequestStatus.Cancelled;
        request.DecidedBy = _user.UserId;
        request.DecidedAt = now;
        request.DecisionNote = dto.Reason.Trim();
        request.UpdatedAt = now;
        request.UpdatedBy = _user.UserId;

        _audit.Record("PurchaseRequestCancelled", "PurchaseRequest", id, null, new { request.PrNumber, Reason = request.DecisionNote });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DiscardAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Request) throw new ForbiddenException();

        var request = await LoadAsync(id, withLines: true, ct);
        if (request.CreatedBy != _user.UserId) throw new ForbiddenException("Only the author can discard this request.");
        if (request.Status != PurchaseRequestStatus.Draft)
            throw new BusinessRuleException("Only a draft can be discarded. A submitted request is kept for the record.");

        _audit.Record("PurchaseRequestDiscarded", "PurchaseRequest", id, Snapshot(request), null);
        _repo.RemoveRequest(request);                   // a draft has no history yet, so it is safe to remove
        await _repo.SaveAsync(ct);
    }

    // ---------- private rules ----------

    private async Task<PurchaseRequest> LoadAsync(long id, bool withLines, CancellationToken ct) =>
        await _repo.GetRequestEntityAsync(id, _access.Scope(), withLines, ct) ?? throw new NotFoundException("Purchase request not found.");

    private async Task EnsureProjectOpenAsync(long projectId, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(projectId, track: false, ct);
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("The project is completed, so its requests cannot be changed.");
    }

    // The request must be yours, still a draft, and its project not completed.
    private async Task<PurchaseRequest> LoadOwnDraftAsync(long id, CancellationToken ct)
    {
        var request = await LoadAsync(id, withLines: true, ct);
        if (request.CreatedBy != _user.UserId) throw new ForbiddenException("Only the author can change this request.");
        if (request.Status != PurchaseRequestStatus.Draft)
            throw new BusinessRuleException($"A {request.Status} request cannot be changed.");
        await EnsureProjectOpenAsync(request.ProjectId, ct);
        return request;
    }

    private async Task<PurchaseRequest> LoadSubmittedForDecisionAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Approve) throw new ForbiddenException("Only an approver can do this.");

        var request = await LoadAsync(id, withLines: false, ct);
        if (request.Status != PurchaseRequestStatus.Submitted)
            throw new BusinessRuleException($"Only a submitted request can be approved or rejected. This one is {request.Status}.");
        await EnsureProjectOpenAsync(request.ProjectId, ct);
        return request;
    }

    // Every material must exist and be active, and each quantity must fit its unit.
    private async Task<Dictionary<long, MaterialUnitInfo>> CheckLinesAsync(IReadOnlyList<PurchaseRequestLineInput> lines, CancellationToken ct)
    {
        var found = await _repo.GetMaterialsAsync(_user.OrganizationId, lines.Select(l => l.MaterialId).ToList(), ct);
        foreach (var l in lines)
        {
            if (!found.TryGetValue(l.MaterialId, out var m)) throw new BusinessRuleException("One of the materials does not exist.");
            if (!m.IsActive) throw new BusinessRuleException($"{m.Name} is switched off.");
            if (!InventoryRules.ScaleOk(l.Quantity, m.UnitDecimals))
                throw new BusinessRuleException($"{m.Name} is counted in {m.UnitCode}, which allows {m.UnitDecimals} decimal place(s).");
        }
        return found;
    }

    private static object Snapshot(PurchaseRequest r) => new
    {
        r.PrNumber,
        r.ProjectId,
        RequiredBy = r.RequiredByDate.ToString("yyyy-MM-dd"),
        Priority = r.Priority.ToString(),
        r.Notes,
        Status = r.Status.ToString(),
        Lines = r.Lines.Select(l => new { l.MaterialId, l.Quantity }).ToList()
    };
}