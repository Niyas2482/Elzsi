using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Tasks;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class TaskRepository : ITaskRepository
{
    private readonly AppDbContext _db;

    public TaskRepository(AppDbContext db) => _db = db;

    // Admin: every active task in the company.
    // Anyone else, on his own projects only:
    //   a main task if it is given to him,
    //   a sub-task if its main task is given to him, or the sub-task itself is given to him.
    private IQueryable<TaskItem> Scoped(DataScope scope)
    {
        var query = _db.TaskItems.Where(t => t.OrganizationId == scope.OrganizationId && t.IsActive);
        if (scope.IsAdmin) return query;

        var userId = scope.UserId;
        var ids = scope.ProjectIds;
        return query.Where(t => ids.Contains(t.ProjectId) && (
            (t.ParentTaskId == null && t.AssigneeUserId == userId) ||
            (t.ParentTaskId != null &&
                ((t.ParentTask != null && t.ParentTask.AssigneeUserId == userId) || t.AssigneeUserId == userId))));
    }

    private IQueryable<TaskDto> ToDtos(IQueryable<TaskItem> query) =>
        query.Select(t => new TaskDto
        {
            Id = t.Id,
            ProjectId = t.ProjectId,
            ProjectCode = t.Project.ProjectCode,
            ProjectName = t.Project.ProjectName,
            ProjectCompleted = t.Project.Status == ProjectStatus.Completed,
            ParentTaskId = t.ParentTaskId,
            ParentTitle = t.ParentTask != null ? t.ParentTask.Title : null,
            ParentStatus = t.ParentTask != null ? (TaskItemStatus?)t.ParentTask.Status : null,
            Title = t.Title,
            Description = t.Description,
            AssigneeUserId = t.AssigneeUserId,
            AssigneeWorkerId = t.AssigneeWorkerId,
            AssigneeName = t.AssigneeUser != null ? t.AssigneeUser.FullName
                         : (t.AssigneeWorker != null ? t.AssigneeWorker.FullName : null),
            AssigneeKind = t.AssigneeUserId != null ? "User" : (t.AssigneeWorkerId != null ? "Worker" : null),
            AssigneeDetail = t.AssigneeWorker != null ? t.AssigneeWorker.Trade.Name : null,
            Priority = t.Priority,
            StartDate = t.StartDate,
            DueDate = t.DueDate,
            Status = t.Status,
            ProgressPercent = t.ProgressPercent,
            CompletedAt = t.CompletedAt,
            SubTaskCount = t.SubTasks.Count(s => s.IsActive),
            SubTasksDone = t.SubTasks.Count(s => s.IsActive && s.Status == TaskItemStatus.Completed),
            CreatedByName = _db.Users.Where(u => u.Id == t.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = t.CreatedAt,
            RowVersion = t.RowVersion
        });

    // ---------- reads ----------

    public async Task<PagedResult<TaskDto>> SearchAsync(DataScope scope, DateOnly today, TaskListQuery q, CancellationToken ct)
    {
        var userId = scope.UserId;
        var query = Scoped(scope).AsNoTracking();

        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(t => t.ProjectId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(t => t.Status == s); }
        if (q.Priority.HasValue) { var p = q.Priority.Value; query = query.Where(t => t.Priority == p); }
        if (q.TopLevel == true) query = query.Where(t => t.ParentTaskId == null);
        if (q.TopLevel == false) query = query.Where(t => t.ParentTaskId != null);
        if (q.ParentTaskId.HasValue) { var pid = q.ParentTaskId.Value; query = query.Where(t => t.ParentTaskId == pid); }
        if (q.Mine == true) query = query.Where(t => t.AssigneeUserId == userId);
        if (q.Overdue == true) query = query.Where(t => t.Status != TaskItemStatus.Completed && t.DueDate < today);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(t => t.Title.Contains(s) ||
                (t.AssigneeUser != null && t.AssigneeUser.FullName.Contains(s)) ||
                (t.AssigneeWorker != null && t.AssigneeWorker.FullName.Contains(s)));
        }

        IOrderedQueryable<TaskItem> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("title", false) => query.OrderBy(t => t.Title),
            ("title", true) => query.OrderByDescending(t => t.Title),
            ("project", false) => query.OrderBy(t => t.Project.ProjectCode),
            ("project", true) => query.OrderByDescending(t => t.Project.ProjectCode),
            ("due", false) => query.OrderBy(t => t.DueDate),
            ("due", true) => query.OrderByDescending(t => t.DueDate),
            ("priority", false) => query.OrderBy(t => t.Priority),
            ("priority", true) => query.OrderByDescending(t => t.Priority),
            ("status", false) => query.OrderBy(t => t.Status),
            ("status", true) => query.OrderByDescending(t => t.Status),
            ("progress", false) => query.OrderBy(t => t.ProgressPercent),
            ("progress", true) => query.OrderByDescending(t => t.ProgressPercent),
            ("created", false) => query.OrderBy(t => t.CreatedAt),
            ("created", true) => query.OrderByDescending(t => t.CreatedAt),
            _ => query.OrderBy(t => t.DueDate)
        };

        return await ToDtos(ordered.ThenBy(t => t.Id)).ToPagedAsync(q, ct);
    }

    public Task<TaskDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct) =>
        ToDtos(Scoped(scope).AsNoTracking().Where(t => t.Id == id)).FirstOrDefaultAsync(ct);

    public Task<List<TaskDto>> SubTasksAsync(long parentId, DataScope scope, CancellationToken ct) =>
        ToDtos(Scoped(scope).AsNoTracking().Where(t => t.ParentTaskId == parentId)
                .OrderBy(t => t.DueDate).ThenBy(t => t.Id))
            .ToListAsync(ct);

    public Task<bool> TopLevelExistsAsync(long id, DataScope scope, CancellationToken ct) =>
        Scoped(scope).AnyAsync(t => t.Id == id && t.ParentTaskId == null, ct);

    public Task<TaskItem?> GetEntityAsync(long id, DataScope scope, CancellationToken ct) =>
        Scoped(scope).FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task<TaskSummaryDto> SummaryAsync(DataScope scope, DateOnly today, CancellationToken ct)
    {
        var query = Scoped(scope).AsNoTracking();

        var rows = await query.GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        int Count(TaskItemStatus s) => rows.Where(r => r.Status == s).Select(r => r.Count).FirstOrDefault();

        return new TaskSummaryDto
        {
            Total = rows.Sum(r => r.Count),
            ToDo = Count(TaskItemStatus.ToDo),
            InProgress = Count(TaskItemStatus.InProgress),
            UnderReview = Count(TaskItemStatus.UnderReview),
            Completed = Count(TaskItemStatus.Completed),
            Overdue = await query.CountAsync(t => t.Status != TaskItemStatus.Completed && t.DueDate < today, ct)
        };
    }

    // ---------- tree helpers ----------

    public Task<TaskItem> GetByIdAsync(long id, CancellationToken ct) =>
        _db.TaskItems.FirstAsync(t => t.Id == id, ct);

    public Task<List<TaskItemStatus>> SubStatusesAsync(long taskId, CancellationToken ct) =>
        _db.TaskItems.Where(s => s.ParentTaskId == taskId && s.IsActive).Select(s => s.Status).ToListAsync(ct);

    public Task<DateOnly?> LatestSubDueAsync(long taskId, CancellationToken ct) =>
        _db.TaskItems.Where(s => s.ParentTaskId == taskId && s.IsActive).MaxAsync(s => (DateOnly?)s.DueDate, ct);

    public Task<bool> HasActiveSubTasksAsync(long taskId, CancellationToken ct) =>
        _db.TaskItems.AnyAsync(s => s.ParentTaskId == taskId && s.IsActive, ct);

    public Task<List<TaskItem>> ActiveSubTasksAsync(long taskId, CancellationToken ct) =>
        _db.TaskItems.Where(s => s.ParentTaskId == taskId && s.IsActive).ToListAsync(ct);

    public Task<List<int>> ProgressValuesAsync(long parentId, long excludeTaskId, CancellationToken ct) =>
        _db.TaskItems
            .Where(t => t.ParentTaskId == parentId && t.IsActive && t.Id != excludeTaskId)
            .Select(t => (int)t.ProgressPercent)
            .ToListAsync(ct);

    // ---------- assignee lists and checks ----------

    public Task<List<TaskOptionDto>> WorkerOptionsAsync(long orgId, long projectId, DateOnly today, CancellationToken ct) =>
        _db.Workers.AsNoTracking()
            .Where(w => w.OrganizationId == orgId && w.Status == WorkerStatus.Active &&
                        w.Assignments.Any(a => a.ProjectId == projectId && a.FromDate <= today &&
                                               (a.ToDate == null || a.ToDate >= today)))
            .OrderBy(w => w.FullName)
            .Select(w => new TaskOptionDto { Id = w.Id, Name = w.FullName, Detail = w.Trade.Name + " · " + w.WorkerCode })
            .ToListAsync(ct);

    public Task<List<TaskOptionDto>> EmployeeOptionsAsync(long projectId, string[] nonEmployeeRoles, CancellationToken ct) =>
        _db.ProjectMembers.AsNoTracking()
            .Where(m => m.ProjectId == projectId && m.IsActive && m.User.IsActive &&
                        !m.User.UserRoles.Any(ur => nonEmployeeRoles.Contains(ur.Role.Name)))
            .OrderBy(m => m.User.FullName)
            .Select(m => new TaskOptionDto
            {
                Id = m.UserId,
                Name = m.User.FullName,
                Detail = m.User.UserRoles.Select(ur => ur.Role.Name).FirstOrDefault()
            })
            .ToListAsync(ct);

    public Task<List<TaskOptionDto>> ManagerOptionsAsync(long projectId, string[] managerRoles, CancellationToken ct) =>
        _db.ProjectMembers.AsNoTracking()
            .Where(m => m.ProjectId == projectId && m.IsActive && m.User.IsActive &&
                        m.User.UserRoles.Any(ur => managerRoles.Contains(ur.Role.Name)))
            .OrderBy(m => m.User.FullName)
            .Select(m => new TaskOptionDto { Id = m.UserId, Name = m.User.FullName, Detail = m.User.Email })
            .ToListAsync(ct);

    public Task<bool> IsManagerOnProjectAsync(long orgId, long userId, long projectId, string[] managerRoles, CancellationToken ct) =>
        _db.Users.AnyAsync(u =>
            u.Id == userId && u.OrganizationId == orgId && u.IsActive &&
            u.UserRoles.Any(ur => managerRoles.Contains(ur.Role.Name)) &&
            _db.ProjectMembers.Any(m => m.ProjectId == projectId && m.UserId == u.Id && m.IsActive), ct);

    public Task<bool> IsEmployeeOnProjectAsync(long orgId, long userId, long projectId, string[] nonEmployeeRoles, CancellationToken ct) =>
        _db.Users.AnyAsync(u =>
            u.Id == userId && u.OrganizationId == orgId && u.IsActive &&
            !u.UserRoles.Any(ur => nonEmployeeRoles.Contains(ur.Role.Name)) &&
            _db.ProjectMembers.Any(m => m.ProjectId == projectId && m.UserId == u.Id && m.IsActive), ct);

    public Task<bool> IsWorkerActiveOnProjectAsync(long orgId, long workerId, long projectId, DateOnly today, CancellationToken ct) =>
        _db.Workers.AnyAsync(w =>
            w.Id == workerId && w.OrganizationId == orgId && w.Status == WorkerStatus.Active &&
            w.Assignments.Any(a => a.ProjectId == projectId && a.FromDate <= today &&
                                   (a.ToDate == null || a.ToDate >= today)), ct);

    // ---------- writes ----------

    public void Add(TaskItem task) => _db.TaskItems.Add(task);

    public void SetOriginalRowVersion(TaskItem task, byte[] rowVersion) =>
        _db.Entry(task).Property(t => t.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}