using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Workers;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class WorkerRepository : IWorkerRepository
{
    private readonly AppDbContext _db;

    public WorkerRepository(AppDbContext db) => _db = db;

    // Admin: every worker in the company.
    // Anyone else: only workers who are currently (or soon) on one of their own projects.
    private IQueryable<Worker> Scoped(DataScope scope, DateOnly today)
    {
        var query = _db.Workers.Where(w => w.OrganizationId == scope.OrganizationId);
        if (scope.IsAdmin) return query;

        var ids = scope.ProjectIds;
        return query.Where(w => w.Assignments.Any(a =>
            ids.Contains(a.ProjectId) && (a.ToDate == null || a.ToDate >= today)));
    }

    private static IQueryable<WorkerDto> ToDtos(IQueryable<Worker> query, DataScope scope, DateOnly today)
    {
        var isAdmin = scope.IsAdmin;
        var ids = scope.ProjectIds;

        return query.Select(w => new WorkerDto
        {
            Id = w.Id,
            WorkerCode = w.WorkerCode,
            FullName = w.FullName,
            Phone = w.Phone,
            TradeId = w.TradeId,
            TradeName = w.Trade.Name,
            WageType = w.WageType,
            WageRate = w.WageRate,
            JoiningDate = w.JoiningDate,
            LeavingDate = w.LeavingDate,
            Status = w.Status,
            // A manager only sees the projects that are his own, never another manager's.
            CurrentProjects = w.Assignments
                .Where(a => (a.ToDate == null || a.ToDate >= today) && (isAdmin || ids.Contains(a.ProjectId)))
                .OrderBy(a => a.Project.ProjectCode)
                .Select(a => new WorkerProjectDto
                {
                    ProjectId = a.ProjectId,
                    ProjectCode = a.Project.ProjectCode,
                    ProjectName = a.Project.ProjectName
                })
                .ToList(),
            RowVersion = w.RowVersion
        });
    }

    // ---------- reads ----------

    public async Task<PagedResult<WorkerDto>> SearchAsync(DataScope scope, DateOnly today, WorkerListQuery q, CancellationToken ct)
    {
        var query = Scoped(scope, today).AsNoTracking();

        if (q.Status.HasValue) query = query.Where(w => w.Status == q.Status.Value);
        if (q.TradeId.HasValue) query = query.Where(w => w.TradeId == q.TradeId.Value);

        if (q.ProjectId.HasValue)
        {
            var projectId = q.ProjectId.Value;
            query = query.Where(w => w.Assignments.Any(a =>
                a.ProjectId == projectId && (a.ToDate == null || a.ToDate >= today)));
        }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(w => w.FullName.Contains(s) || w.WorkerCode.Contains(s) ||
                                     (w.Phone != null && w.Phone.Contains(s)));
        }

        IOrderedQueryable<Worker> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("code", false) => query.OrderBy(w => w.WorkerCode),
            ("code", true) => query.OrderByDescending(w => w.WorkerCode),
            ("name", false) => query.OrderBy(w => w.FullName),
            ("name", true) => query.OrderByDescending(w => w.FullName),
            ("trade", false) => query.OrderBy(w => w.Trade.Name),
            ("trade", true) => query.OrderByDescending(w => w.Trade.Name),
            ("joiningdate", false) => query.OrderBy(w => w.JoiningDate),
            ("joiningdate", true) => query.OrderByDescending(w => w.JoiningDate),
            ("status", false) => query.OrderBy(w => w.Status),
            ("status", true) => query.OrderByDescending(w => w.Status),
            _ => query.OrderByDescending(w => w.CreatedAt)
        };

        return await ToDtos(ordered.ThenBy(w => w.Id), scope, today).ToPagedAsync(q, ct);
    }

    public Task<WorkerDto?> GetDtoAsync(long id, DataScope scope, DateOnly today, CancellationToken ct) =>
        ToDtos(Scoped(scope, today).AsNoTracking().Where(w => w.Id == id), scope, today).FirstOrDefaultAsync(ct);

    public Task<Worker?> GetEntityAsync(long id, DataScope scope, DateOnly today, bool track, CancellationToken ct)
    {
        var query = Scoped(scope, today);
        if (!track) query = query.AsNoTracking();
        return query.FirstOrDefaultAsync(w => w.Id == id, ct);
    }

    public Task<bool> ExistsAsync(long id, DataScope scope, DateOnly today, CancellationToken ct) =>
        Scoped(scope, today).AnyAsync(w => w.Id == id, ct);

    public Task<List<AssignmentDto>> AssignmentsAsync(long workerId, DataScope scope, DateOnly today, CancellationToken ct)
    {
        var query = _db.WorkerProjectAssignments.AsNoTracking().Where(a => a.WorkerId == workerId);

        if (!scope.IsAdmin)
        {
            var ids = scope.ProjectIds;
            query = query.Where(a => ids.Contains(a.ProjectId));       // never show another manager's projects
        }

        return query
            .OrderByDescending(a => a.FromDate).ThenByDescending(a => a.Id)
            .Select(a => new AssignmentDto
            {
                Id = a.Id,
                ProjectId = a.ProjectId,
                ProjectCode = a.Project.ProjectCode,
                ProjectName = a.Project.ProjectName,
                FromDate = a.FromDate,
                ToDate = a.ToDate,
                IsCurrent = a.ToDate == null || a.ToDate >= today
            })
            .ToListAsync(ct);
    }

    // ---------- checks and assignment helpers ----------

    public Task<bool> TradeUsableAsync(long orgId, long tradeId, long? keepTradeId, CancellationToken ct) =>
        _db.WorkerTrades.AnyAsync(t =>
            t.Id == tradeId && t.OrganizationId == orgId && (t.IsActive || t.Id == keepTradeId), ct);

    public Task<List<WorkerProjectAssignment>> OpenAssignmentsAsync(long workerId, DateOnly leaving, CancellationToken ct) =>
        _db.WorkerProjectAssignments
            .Where(a => a.WorkerId == workerId && (a.ToDate == null || a.ToDate > leaving))
            .ToListAsync(ct);

    public Task<bool> HasOpenAssignmentsOutsideAsync(long workerId, DateOnly leaving, IQueryable<long> projectIds, CancellationToken ct) =>
        _db.WorkerProjectAssignments.AnyAsync(a =>
            a.WorkerId == workerId && (a.ToDate == null || a.ToDate > leaving) && !projectIds.Contains(a.ProjectId), ct);

    public Task<bool> OverlapExistsAsync(long workerId, long projectId, DateOnly from, DateOnly? to, CancellationToken ct) =>
        _db.WorkerProjectAssignments.AnyAsync(a =>
            a.WorkerId == workerId && a.ProjectId == projectId &&
            (a.ToDate == null || a.ToDate >= from) &&
            (to == null || a.FromDate <= to), ct);

    public Task<WorkerProjectAssignment?> GetAssignmentAsync(long assignmentId, long workerId, long orgId, CancellationToken ct) =>
        _db.WorkerProjectAssignments.FirstOrDefaultAsync(
            a => a.Id == assignmentId && a.WorkerId == workerId && a.OrganizationId == orgId, ct);

    // ---------- writes ----------

    public void Add(Worker worker) => _db.Workers.Add(worker);
    public void AddAssignment(WorkerProjectAssignment assignment) => _db.WorkerProjectAssignments.Add(assignment);

    public void SetOriginalRowVersion(Worker worker, byte[] rowVersion) =>
        _db.Entry(worker).Property(w => w.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}