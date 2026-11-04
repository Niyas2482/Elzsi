using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Subcontractors;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

public class ContractService : IContractService
{
    private readonly IContractRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;
    private readonly INumberSequenceService _numbers;

    public ContractService(IContractRepository repo, ICurrentUser user, IProjectAccessService access,
        IAuditService audit, IPermissionChecker perms, INumberSequenceService numbers)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
        _numbers = numbers;
    }

    private sealed record Caps(bool Write, bool Progress, bool Approve);

    private async Task<Caps> GetCapsAsync(CancellationToken ct) => new(
        await _perms.HasAsync(Permissions.ContractsWrite, ct),
        await _perms.HasAsync(Permissions.ContractsProgress, ct),
        await _perms.HasAsync(Permissions.ContractsApprove, ct));

    private static void Decorate(ContractDto c, Caps caps, DateOnly today)
    {
        var open = !c.ProjectCompleted;
        var active = c.Status == ContractStatus.Active;

        c.CurrentValue = c.ContractValue + c.ApprovedVariations;
        c.IsOverdue = active && c.EndDate < today && c.CompletionPercent < 100m;
        c.CanEdit = caps.Write && c.Status == ContractStatus.Draft && open;
        c.CanUpdateProgress = caps.Progress && active && open;
        c.CanProposeVariation = caps.Progress && active && open;
        c.AllowedNext = caps.Write ? ContractRules.NextStatuses(c.Status, c.CompletionPercent) : new List<ContractStatus>();
    }

    // ---------- read ----------

    public async Task<PagedResult<ContractDto>> ListAsync(ContractListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);   // 404 if this project is not yours

        var today = IndiaTime.Today;
        var page = await _repo.SearchAsync(_access.Scope(), today, q, ct);
        var caps = await GetCapsAsync(ct);
        foreach (var c in page.Items) Decorate(c, caps, today);
        return page;
    }

    public async Task<ContractDto> GetAsync(long id, CancellationToken ct)
    {
        var today = IndiaTime.Today;
        var dto = await _repo.GetDtoAsync(id, _access.Scope(), today, ct) ?? throw new NotFoundException("Contract not found.");
        Decorate(dto, await GetCapsAsync(ct), today);
        return dto;
    }

    public async Task<List<VariationDto>> VariationsAsync(long id, CancellationToken ct)
    {
        var contract = await GetAsync(id, ct);                      // 404 if you may not see it
        var list = await _repo.VariationsAsync(id, ct);
        var caps = await GetCapsAsync(ct);

        foreach (var v in list)
            v.CanDecide = caps.Approve && v.Status == VariationStatus.Pending &&
                          contract.Status == ContractStatus.Active && !contract.ProjectCompleted;
        return list;
    }

    // ---------- create / edit ----------

    public async Task<ContractDto> CreateAsync(CreateContractDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();

        var orgId = _user.OrganizationId;
        var project = await _access.GetProjectAsync(dto.ProjectId, track: false, ct);   // 404 if not allowed
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("Contracts cannot be added to a completed project.");

        if (!await _repo.SubcontractorUsableAsync(orgId, dto.SubcontractorId, ct))
            throw new BusinessRuleException("The selected subcontractor does not exist or is switched off.");

        var number = await _numbers.NextAsync(orgId, "SC", ct);   // saved straight away, before the contract is added

        var contract = new SubcontractContract
        {
            OrganizationId = orgId,
            ProjectId = project.Id,
            SubcontractorId = dto.SubcontractorId,
            ContractNumber = $"SC-{number:D6}",
            Scope = dto.Scope.Trim(),
            ContractValue = dto.ContractValue,
            RetentionPercent = dto.RetentionPercent,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            Status = ContractStatus.Draft,
            CreatedBy = _user.UserId
        };

        _repo.Add(contract);
        await _repo.SaveAsync(ct);

        _audit.Record("ContractCreated", "SubcontractContract", contract.Id, null, Snapshot(contract));
        await _repo.SaveAsync(ct);

        return await GetAsync(contract.Id, ct);
    }

    public async Task<ContractDto> UpdateAsync(long id, UpdateContractDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();

        var contract = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Contract not found.");

        if (contract.Status != ContractStatus.Draft)
            throw new BusinessRuleException("Only a draft contract can be edited. Use variations to change an active contract.");
        await EnsureProjectOpenAsync(contract.ProjectId, ct);

        var old = Snapshot(contract);

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(contract, dto.RowVersion);

        contract.Scope = dto.Scope.Trim();
        contract.ContractValue = dto.ContractValue;
        contract.RetentionPercent = dto.RetentionPercent;
        contract.StartDate = dto.StartDate;
        contract.EndDate = dto.EndDate;
        contract.UpdatedAt = DateTime.UtcNow;
        contract.UpdatedBy = _user.UserId;

        _audit.Record("ContractUpdated", "SubcontractContract", id, old, Snapshot(contract));
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    // ---------- status ----------

    public async Task<ContractDto> ChangeStatusAsync(long id, ChangeContractStatusDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();

        var contract = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Contract not found.");

        if (contract.Status == dto.Status)
            throw new BusinessRuleException($"The contract is already {contract.Status}.");

        var allowed = ContractRules.NextStatuses(contract.Status, contract.CompletionPercent);
        if (!allowed.Contains(dto.Status))
        {
            if (dto.Status == ContractStatus.Completed && contract.Status == ContractStatus.Active)
                throw new BusinessRuleException("A contract can only be completed when its completion is 100%.");
            throw new BusinessRuleException($"A contract cannot change from {contract.Status} to {dto.Status}.");
        }

        if (dto.Status == ContractStatus.Active) await EnsureProjectOpenAsync(contract.ProjectId, ct);

        var oldStatus = contract.Status;
        contract.Status = dto.Status;
        contract.UpdatedAt = DateTime.UtcNow;
        contract.UpdatedBy = _user.UserId;

        _audit.Record("ContractStatusChanged", "SubcontractContract", id,
            new { Status = oldStatus.ToString() }, new { Status = dto.Status.ToString() });
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task<ContractDto> UpdateCompletionAsync(long id, UpdateCompletionDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Progress) throw new ForbiddenException();

        var contract = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Contract not found.");

        if (contract.Status != ContractStatus.Active)
            throw new BusinessRuleException("Completion can only be updated on an active contract.");
        await EnsureProjectOpenAsync(contract.ProjectId, ct);

        var newValue = Math.Round(dto.CompletionPercent, 2);
        if (newValue == contract.CompletionPercent)
            throw new BusinessRuleException("Nothing changed. Enter a different completion percentage.");

        var old = contract.CompletionPercent;

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(contract, dto.RowVersion);

        contract.CompletionPercent = newValue;
        contract.UpdatedAt = DateTime.UtcNow;
        contract.UpdatedBy = _user.UserId;

        _audit.Record("ContractCompletionUpdated", "SubcontractContract", id,
            new { CompletionPercent = old }, new { CompletionPercent = newValue });
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    // ---------- variations ----------

    public async Task<VariationDto> ProposeVariationAsync(long id, ProposeVariationDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Progress) throw new ForbiddenException();

        var contract = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Contract not found.");

        if (contract.Status != ContractStatus.Active)
            throw new BusinessRuleException("Variations can only be proposed on an active contract.");
        await EnsureProjectOpenAsync(contract.ProjectId, ct);

        // Early feedback: the contract value must stay above zero.
        var approved = await _repo.ApprovedTotalAsync(id, ct);
        if (contract.ContractValue + approved + dto.Amount <= 0)
            throw new BusinessRuleException("This variation would reduce the contract value to zero or below.");

        var variation = new ContractVariation
        {
            OrganizationId = contract.OrganizationId,
            ContractId = id,
            VariationNumber = await _repo.NextVariationNumberAsync(id, ct),
            Description = dto.Description.Trim(),
            Amount = dto.Amount,
            CreatedBy = _user.UserId
        };
        _repo.AddVariation(variation);

        try
        {
            await _repo.SaveAsync(ct);               // the unique index guards the number if two people propose at once
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException("Another variation was added at the same moment. Please try again.");
        }

        _audit.Record("VariationProposed", "SubcontractContract", id, null,
            new { variation.VariationNumber, variation.Amount, variation.Description });
        await _repo.SaveAsync(ct);

        return await OneVariationAsync(id, variation.Id, ct);
    }

    public Task<VariationDto> ApproveVariationAsync(long id, long variationId, ApproveVariationDto dto, CancellationToken ct) =>
        DecideAsync(id, variationId, approve: true, dto.Note, ct);

    public Task<VariationDto> RejectVariationAsync(long id, long variationId, RejectVariationDto dto, CancellationToken ct) =>
        DecideAsync(id, variationId, approve: false, dto.Note, ct);

    private async Task<VariationDto> DecideAsync(long id, long variationId, bool approve, string? note, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Approve) throw new ForbiddenException("Only a user with approval rights can decide a variation.");

        var contract = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Contract not found.");
        var variation = await _repo.GetVariationAsync(variationId, id, ct) ?? throw new NotFoundException("Variation not found.");

        if (contract.Status != ContractStatus.Active)
            throw new BusinessRuleException("Variations can only be decided on an active contract.");
        await EnsureProjectOpenAsync(contract.ProjectId, ct);

        if (variation.Status != VariationStatus.Pending)
            throw new BusinessRuleException($"This variation is already {variation.Status}.");

        if (approve)
        {
            var approved = await _repo.ApprovedTotalAsync(id, ct);
            if (contract.ContractValue + approved + variation.Amount <= 0)
                throw new BusinessRuleException("Approving this variation would reduce the contract value to zero or below.");
        }

        var now = DateTime.UtcNow;
        variation.Status = approve ? VariationStatus.Approved : VariationStatus.Rejected;
        variation.DecidedBy = _user.UserId;
        variation.DecidedAt = now;
        variation.DecisionNote = note.ToNullIfBlank();

        // Touching the contract makes two admins deciding at the same time collide (409) instead of both winning.
        contract.UpdatedAt = now;
        contract.UpdatedBy = _user.UserId;

        _audit.Record(approve ? "VariationApproved" : "VariationRejected", "SubcontractContract", id, null,
            new { variation.VariationNumber, variation.Amount, Note = variation.DecisionNote });
        await _repo.SaveAsync(ct);

        return await OneVariationAsync(id, variationId, ct);
    }

    // ---------- helpers ----------

    private async Task<VariationDto> OneVariationAsync(long contractId, long variationId, CancellationToken ct) =>
        (await VariationsAsync(contractId, ct)).First(v => v.Id == variationId);

    private async Task EnsureProjectOpenAsync(long projectId, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(projectId, track: false, ct);
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("The project is completed, so its contracts cannot be changed.");
    }

    private static object Snapshot(SubcontractContract c) => new
    {
        c.ContractNumber,
        c.ProjectId,
        c.SubcontractorId,
        c.Scope,
        c.ContractValue,
        c.RetentionPercent,
        StartDate = c.StartDate.ToString("yyyy-MM-dd"),
        EndDate = c.EndDate.ToString("yyyy-MM-dd"),
        Status = c.Status.ToString(),
        c.CompletionPercent
    };
}