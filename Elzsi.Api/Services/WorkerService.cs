using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Workers;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class WorkerService : IWorkerService
{
    private readonly IWorkerRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly INumberSequenceService _numbers;

    public WorkerService(IWorkerRepository repo, ICurrentUser user, IProjectAccessService access,
        IAuditService audit, INumberSequenceService numbers)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
        _numbers = numbers;
    }

    // ---------- read ----------

    public async Task<PagedResult<WorkerDto>> ListAsync(WorkerListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);   // 404 if this project is not yours

        return await _repo.SearchAsync(_access.Scope(), IndiaTime.Today, q, ct);
    }

    public async Task<WorkerDto> GetAsync(long id, CancellationToken ct) =>
        await _repo.GetDtoAsync(id, _access.Scope(), IndiaTime.Today, ct)
        ?? throw new NotFoundException("Worker not found.");

    // ---------- create / update ----------

    public async Task<WorkerDto> CreateAsync(CreateWorkerDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;

        Project? project = null;
        if (dto.ProjectId.HasValue)
            project = await _access.GetProjectAsync(dto.ProjectId.Value, track: false, ct);   // 404 if not allowed
        else if (!_user.IsAdmin)
            throw new BusinessRuleException("Select the project this worker will be assigned to.");

        if (project?.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("Workers cannot be assigned to a completed project.");

        await EnsureTradeAsync(dto.TradeId, keepTradeId: null, ct);

        var number = await _numbers.NextAsync(orgId, "WRK", ct);   // saved straight away, before the worker is added

        var worker = new Worker
        {
            OrganizationId = orgId,
            WorkerCode = $"WRK-{number:D6}",
            FullName = dto.FullName.Trim(),
            Phone = dto.Phone.ToNullIfBlank(),
            TradeId = dto.TradeId,
            WageType = dto.WageType,
            WageRate = dto.WageRate,
            JoiningDate = dto.JoiningDate,
            Status = WorkerStatus.Active,
            CreatedBy = _user.UserId
        };

        if (project is not null)
        {
            worker.Assignments.Add(new WorkerProjectAssignment
            {
                OrganizationId = orgId,
                ProjectId = project.Id,
                FromDate = dto.JoiningDate,
                CreatedBy = _user.UserId
            });
        }

        _repo.Add(worker);
        await _repo.SaveAsync(ct);

        _audit.Record("WorkerCreated", "Worker", worker.Id, null, Snapshot(worker));
        await _repo.SaveAsync(ct);

        return await GetAsync(worker.Id, ct);
    }

    public async Task<WorkerDto> UpdateAsync(long id, UpdateWorkerDto dto, CancellationToken ct)
    {
        var worker = await _repo.GetEntityAsync(id, _access.Scope(), IndiaTime.Today, track: true, ct)
                     ?? throw new NotFoundException("Worker not found.");

        if (worker.Status == WorkerStatus.Left)
            throw new BusinessRuleException("A worker who has left cannot be edited.");

        await EnsureTradeAsync(dto.TradeId, keepTradeId: worker.TradeId, ct);

        var old = Snapshot(worker);

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(worker, dto.RowVersion);

        worker.FullName = dto.FullName.Trim();
        worker.Phone = dto.Phone.ToNullIfBlank();
        worker.TradeId = dto.TradeId;
        worker.WageType = dto.WageType;
        worker.WageRate = dto.WageRate;
        worker.JoiningDate = dto.JoiningDate;
        worker.UpdatedAt = DateTime.UtcNow;
        worker.UpdatedBy = _user.UserId;

        _audit.Record("WorkerUpdated", "Worker", id, old, Snapshot(worker));
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task<WorkerDto> ChangeStatusAsync(long id, ChangeWorkerStatusDto dto, CancellationToken ct)
    {
        var scope = _access.Scope();
        var worker = await _repo.GetEntityAsync(id, scope, IndiaTime.Today, track: true, ct)
                     ?? throw new NotFoundException("Worker not found.");

        if (worker.Status == WorkerStatus.Left)
            throw new BusinessRuleException("A worker who has left cannot be changed.");
        if (dto.Status == worker.Status)
            throw new BusinessRuleException($"The worker is already {worker.Status}.");

        var old = Snapshot(worker);

        if (dto.Status == WorkerStatus.Left)
        {
            var leaving = dto.LeavingDate ?? throw new BusinessRuleException("Leaving date is required.");
            if (leaving < worker.JoiningDate)
                throw new BusinessRuleException("Leaving date cannot be earlier than the joining date.");

            // A manager may only do this if the worker is on his projects alone.
            if (!_user.IsAdmin && await _repo.HasOpenAssignmentsOutsideAsync(id, leaving, scope.ProjectIds, ct))
                throw new BusinessRuleException("This worker is also on projects you do not manage. Ask an admin to do this.");

            foreach (var a in await _repo.OpenAssignmentsAsync(id, leaving, ct))
                a.ToDate = leaving < a.FromDate ? a.FromDate : leaving;
            worker.LeavingDate = leaving;
        }

        worker.Status = dto.Status;
        worker.UpdatedAt = DateTime.UtcNow;
        worker.UpdatedBy = _user.UserId;

        _audit.Record("WorkerStatusChanged", "Worker", id, old, Snapshot(worker));
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    // ---------- assignments ----------

    public async Task<List<AssignmentDto>> ListAssignmentsAsync(long id, CancellationToken ct)
    {
        var scope = _access.Scope();
        var today = IndiaTime.Today;

        if (!await _repo.ExistsAsync(id, scope, today, ct))
            throw new NotFoundException("Worker not found.");

        return await _repo.AssignmentsAsync(id, scope, today, ct);
    }

    public async Task AddAssignmentAsync(long id, AddAssignmentDto dto, CancellationToken ct)
    {
        var worker = await _repo.GetEntityAsync(id, _access.Scope(), IndiaTime.Today, track: false, ct)
                     ?? throw new NotFoundException("Worker not found.");

        if (worker.Status == WorkerStatus.Left)
            throw new BusinessRuleException("A worker who has left cannot be assigned.");

        var project = await _access.GetProjectAsync(dto.ProjectId, track: false, ct);   // 404 if not allowed
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("Workers cannot be assigned to a completed project.");

        if (dto.FromDate < worker.JoiningDate)
            throw new BusinessRuleException("An assignment cannot start before the worker's joining date.");

        if (await _repo.OverlapExistsAsync(id, dto.ProjectId, dto.FromDate, dto.ToDate, ct))
            throw new ConflictException("This worker is already assigned to this project for overlapping dates.");

        _repo.AddAssignment(new WorkerProjectAssignment
        {
            OrganizationId = _user.OrganizationId,
            WorkerId = id,
            ProjectId = dto.ProjectId,
            FromDate = dto.FromDate,
            ToDate = dto.ToDate,
            CreatedBy = _user.UserId
        });
        await _repo.SaveAsync(ct);

        _audit.Record("WorkerAssigned", "Worker", id, null, new
        {
            dto.ProjectId,
            FromDate = dto.FromDate.ToString("yyyy-MM-dd"),
            ToDate = dto.ToDate?.ToString("yyyy-MM-dd")
        });
        await _repo.SaveAsync(ct);
    }

    public async Task EndAssignmentAsync(long id, long assignmentId, EndAssignmentDto dto, CancellationToken ct)
    {
        if (!await _repo.ExistsAsync(id, _access.Scope(), IndiaTime.Today, ct))
            throw new NotFoundException("Worker not found.");

        var assignment = await _repo.GetAssignmentAsync(assignmentId, id, _user.OrganizationId, ct)
                         ?? throw new NotFoundException("Assignment not found.");

        await _access.GetProjectAsync(assignment.ProjectId, track: false, ct);   // 404 if this is not your project

        if (dto.ToDate < assignment.FromDate)
            throw new BusinessRuleException("The end date cannot be earlier than the start date.");
        if (assignment.ToDate.HasValue && assignment.ToDate.Value <= dto.ToDate)
            throw new BusinessRuleException("This assignment already ends on or before that date.");

        var oldEnd = assignment.ToDate;
        assignment.ToDate = dto.ToDate;

        _audit.Record("WorkerAssignmentEnded", "Worker", id,
            new { assignment.ProjectId, ToDate = oldEnd?.ToString("yyyy-MM-dd") },
            new { assignment.ProjectId, ToDate = dto.ToDate.ToString("yyyy-MM-dd") });
        await _repo.SaveAsync(ct);
    }

    // ---------- helpers ----------

    private async Task EnsureTradeAsync(long tradeId, long? keepTradeId, CancellationToken ct)
    {
        if (!await _repo.TradeUsableAsync(_user.OrganizationId, tradeId, keepTradeId, ct))
            throw new BusinessRuleException("The selected trade does not exist or is switched off.");
    }

    private static object Snapshot(Worker w) => new
    {
        w.WorkerCode,
        w.FullName,
        w.Phone,
        w.TradeId,
        WageType = w.WageType.ToString(),
        w.WageRate,
        JoiningDate = w.JoiningDate.ToString("yyyy-MM-dd"),
        LeavingDate = w.LeavingDate?.ToString("yyyy-MM-dd"),
        Status = w.Status.ToString()
    };
}