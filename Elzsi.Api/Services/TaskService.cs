using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Tasks;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class TaskService : ITaskService
{
    private static readonly string[] ManagerRoles = { Roles.Manager, Roles.ProjectManager };
    private static readonly string[] NonEmployeeRoles = { Roles.Admin, Roles.Manager, Roles.ProjectManager };

    private readonly ITaskRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;

    public TaskService(ITaskRepository repo, ICurrentUser user, IProjectAccessService access,
        IAuditService audit, IPermissionChecker perms)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
    }

    private sealed record Caps(bool Read, bool Write, bool Assign, bool Approve);

    private async Task<Caps> GetCapsAsync(CancellationToken ct) => new(
        await _perms.HasAsync(Permissions.TasksRead, ct),
        await _perms.HasAsync(Permissions.TasksWrite, ct),
        await _perms.HasAsync(Permissions.TasksAssign, ct),
        await _perms.HasAsync(Permissions.TasksApprove, ct));

    private static void Decorate(TaskDto t, Caps caps, DateOnly today)
    {
        var topLevel = t.ParentTaskId == null;
        var open = !t.ProjectCompleted && t.Status != TaskItemStatus.Completed;
        var parentLocked = !topLevel &&
            (t.ParentStatus == TaskItemStatus.UnderReview || t.ParentStatus == TaskItemStatus.Completed);
        var hasSubs = t.SubTaskCount > 0;
        var allDone = hasSubs && t.SubTasksDone == t.SubTaskCount;
        var startedOrNot = t.Status == TaskItemStatus.ToDo || t.Status == TaskItemStatus.InProgress;

        t.IsOverdue = t.Status != TaskItemStatus.Completed && t.DueDate < today;
        t.CanEdit = open && !parentLocked && (topLevel ? caps.Assign : caps.Write);
        t.CanDelete = t.CanEdit;
        t.CanAddSubTask = topLevel && !t.ProjectCompleted && caps.Write && startedOrNot;
        t.CanUpdateProgress = open && !parentLocked && caps.Write && !hasSubs && startedOrNot;

        t.AllowedNext = (t.ProjectCompleted || parentLocked)
            ? new List<TaskItemStatus>()
            : TaskRules.NextStatuses(t.Status, topLevel, hasSubs, allDone, t.ProgressPercent, caps.Write, caps.Approve);
    }

    private async Task<List<TaskDto>> DecorateAsync(List<TaskDto> list, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        var today = IndiaTime.Today;
        foreach (var t in list) Decorate(t, caps, today);
        return list;
    }

    // ---------- read ----------

    public async Task<PagedResult<TaskDto>> ListAsync(TaskListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);   // 404 if this project is not yours

        var page = await _repo.SearchAsync(_access.Scope(), IndiaTime.Today, q, ct);
        await DecorateAsync(page.Items, ct);
        return page;
    }

    public async Task<TaskDto> GetAsync(long id, CancellationToken ct)
    {
        var dto = await _repo.GetDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Task not found.");
        await DecorateAsync(new List<TaskDto> { dto }, ct);
        return dto;
    }

    public async Task<List<TaskDto>> SubTasksAsync(long id, CancellationToken ct)
    {
        var scope = _access.Scope();
        if (!await _repo.TopLevelExistsAsync(id, scope, ct))
            throw new NotFoundException("Task not found.");

        return await DecorateAsync(await _repo.SubTasksAsync(id, scope, ct), ct);
    }

    // ---------- create ----------

    public async Task<TaskDto> CreateAsync(CreateTaskDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        var project = await _access.GetProjectAsync(dto.ProjectId, track: false, ct);   // 404 if not allowed
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("Tasks cannot be added to a completed project.");

        TaskItem? parent = null;
        if (dto.ParentTaskId.HasValue)
        {
            if (!caps.Write) throw new ForbiddenException();

            parent = await _repo.GetEntityAsync(dto.ParentTaskId.Value, _access.Scope(), ct)
                     ?? throw new NotFoundException("Main task not found.");
            if (parent.ParentTaskId != null)
                throw new BusinessRuleException("A sub-task cannot have its own sub-tasks.");
            if (parent.ProjectId != dto.ProjectId)
                throw new BusinessRuleException("The sub-task must belong to the same project as the main task.");
            if (parent.Status is not (TaskItemStatus.ToDo or TaskItemStatus.InProgress))
                throw new BusinessRuleException("Sub-tasks can only be added while the main task is To do or In progress.");

            CheckAgainstParent(dto.DueDate, dto.StartDate, parent);
        }
        else if (!caps.Assign)
        {
            throw new ForbiddenException("Only an admin can create a main task.");
        }

        await ValidateAssigneeAsync(project.Id, dto.AssigneeUserId, dto.AssigneeWorkerId,
            topLevel: parent is null, keepUserId: null, keepWorkerId: null, ct);

        var task = new TaskItem
        {
            OrganizationId = _user.OrganizationId,
            ProjectId = project.Id,
            ParentTaskId = parent?.Id,
            Title = dto.Title.Trim(),
            Description = dto.Description.ToNullIfBlank(),
            AssigneeUserId = dto.AssigneeUserId,
            AssigneeWorkerId = dto.AssigneeWorkerId,
            Priority = dto.Priority,
            StartDate = dto.StartDate,
            DueDate = dto.DueDate,
            CreatedBy = _user.UserId
        };
        _repo.Add(task);

        // A new sub-task starts at 0, so the main task's progress changes in the same save.
        if (parent is not null)
        {
            var progress = await ComputeParentProgressAsync(parent.Id, changedTaskId: 0, changedProgress: 0, ct);
            if (progress.HasValue) parent.ProgressPercent = progress.Value;
            parent.UpdatedAt = DateTime.UtcNow;
            parent.UpdatedBy = _user.UserId;
        }

        await _repo.SaveAsync(ct);

        _audit.Record("TaskCreated", "TaskItem", task.Id, null, Snapshot(task));
        await _repo.SaveAsync(ct);

        return await GetAsync(task.Id, ct);
    }

    // ---------- update ----------

    public async Task<TaskDto> UpdateAsync(long id, UpdateTaskDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        var task = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Task not found.");

        var topLevel = task.ParentTaskId == null;
        if (!(topLevel ? caps.Assign : caps.Write)) throw new ForbiddenException();
        if (task.Status == TaskItemStatus.Completed)
            throw new BusinessRuleException("A completed task cannot be edited.");

        var parent = await LoadOpenContextAsync(task, ct);

        if (parent is not null)
        {
            CheckAgainstParent(dto.DueDate, dto.StartDate, parent);
        }
        else
        {
            // A main task cannot be due before any of its sub-tasks.
            var latestSub = await _repo.LatestSubDueAsync(id, ct);
            if (latestSub.HasValue && dto.DueDate < latestSub.Value)
                throw new BusinessRuleException(
                    $"A sub-task is due on {latestSub.Value:dd MMM yyyy}. The main task cannot be due earlier.");
        }

        await ValidateAssigneeAsync(task.ProjectId, dto.AssigneeUserId, dto.AssigneeWorkerId,
            topLevel, task.AssigneeUserId, task.AssigneeWorkerId, ct);

        var old = Snapshot(task);

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(task, dto.RowVersion);

        task.Title = dto.Title.Trim();
        task.Description = dto.Description.ToNullIfBlank();
        task.Priority = dto.Priority;
        task.StartDate = dto.StartDate;
        task.DueDate = dto.DueDate;
        task.AssigneeUserId = dto.AssigneeUserId;
        task.AssigneeWorkerId = dto.AssigneeWorkerId;
        task.UpdatedAt = DateTime.UtcNow;
        task.UpdatedBy = _user.UserId;

        _audit.Record("TaskUpdated", "TaskItem", id, old, Snapshot(task));
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    // ---------- status ----------

    public async Task<TaskDto> ChangeStatusAsync(long id, ChangeTaskStatusDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write && !caps.Approve) throw new ForbiddenException();

        var task = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Task not found.");
        var parent = await LoadOpenContextAsync(task, ct);
        var topLevel = task.ParentTaskId == null;

        if (task.Status == dto.Status)
            throw new BusinessRuleException($"The task is already {TaskRules.Label(task.Status)}.");

        var subStatuses = await _repo.SubStatusesAsync(id, ct);
        var hasSubs = subStatuses.Count > 0;
        var allDone = hasSubs && subStatuses.All(s => s == TaskItemStatus.Completed);

        var allowed = TaskRules.NextStatuses(task.Status, topLevel, hasSubs, allDone,
            task.ProgressPercent, caps.Write, caps.Approve);

        if (!allowed.Contains(dto.Status))
        {
            if (dto.Status == TaskItemStatus.Completed && topLevel && !caps.Approve)
                throw new ForbiddenException("Only an admin can mark a main task as completed.");
            if (dto.Status == TaskItemStatus.UnderReview && task.Status == TaskItemStatus.InProgress)
                throw new BusinessRuleException(hasSubs
                    ? "All sub-tasks must be completed before the main task can go for review."
                    : "Progress must be 100% before the task can go for review.");
            throw new BusinessRuleException(
                $"A task cannot change from {TaskRules.Label(task.Status)} to {TaskRules.Label(dto.Status)}.");
        }

        var oldStatus = task.Status;
        var now = DateTime.UtcNow;

        task.Status = dto.Status;
        task.UpdatedAt = now;
        task.UpdatedBy = _user.UserId;
        if (dto.Status == TaskItemStatus.Completed)
        {
            task.ProgressPercent = 100;
            task.CompletedAt = now;
        }

        // The first sub-task to start also starts the main task.
        if (parent is not null && dto.Status == TaskItemStatus.InProgress && parent.Status == TaskItemStatus.ToDo)
        {
            parent.Status = TaskItemStatus.InProgress;
            parent.UpdatedAt = now;
            parent.UpdatedBy = _user.UserId;
        }

        _audit.Record("TaskStatusChanged", "TaskItem", id,
            new { Status = oldStatus.ToString() }, new { Status = dto.Status.ToString() });
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    // ---------- progress ----------

    public async Task<TaskDto> UpdateProgressAsync(long id, UpdateTaskProgressDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();

        var task = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Task not found.");
        if (task.Status == TaskItemStatus.Completed)
            throw new BusinessRuleException("A completed task cannot be changed.");
        var parent = await LoadOpenContextAsync(task, ct);

        if (await _repo.HasActiveSubTasksAsync(id, ct))
            throw new BusinessRuleException("This task's progress comes from its sub-tasks. Update the sub-tasks instead.");
        if (task.Status == TaskItemStatus.UnderReview)
            throw new BusinessRuleException("Return the task to In progress before changing its progress.");

        var newProgress = (byte)dto.ProgressPercent;
        if (newProgress == task.ProgressPercent) return await GetAsync(id, ct);

        var oldProgress = task.ProgressPercent;
        var now = DateTime.UtcNow;

        task.ProgressPercent = newProgress;
        task.UpdatedAt = now;
        task.UpdatedBy = _user.UserId;
        if (task.Status == TaskItemStatus.ToDo && newProgress > 0) task.Status = TaskItemStatus.InProgress;

        if (parent is not null)
        {
            var rolled = await ComputeParentProgressAsync(parent.Id, task.Id, newProgress, ct);
            if (rolled.HasValue) parent.ProgressPercent = rolled.Value;
            if (parent.Status == TaskItemStatus.ToDo && newProgress > 0) parent.Status = TaskItemStatus.InProgress;
            parent.UpdatedAt = now;
            parent.UpdatedBy = _user.UserId;
        }

        _audit.Record("TaskProgressUpdated", "TaskItem", id,
            new { ProgressPercent = oldProgress }, new { ProgressPercent = newProgress });
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    // ---------- remove ----------

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        var task = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Task not found.");

        var topLevel = task.ParentTaskId == null;
        if (!(topLevel ? caps.Assign : caps.Write)) throw new ForbiddenException();
        if (task.Status == TaskItemStatus.Completed)
            throw new BusinessRuleException("A completed task cannot be removed.");

        var parent = await LoadOpenContextAsync(task, ct);
        var now = DateTime.UtcNow;
        var removedSubTasks = 0;

        if (topLevel)
        {
            var subs = await _repo.ActiveSubTasksAsync(id, ct);
            if (subs.Any(s => s.Status == TaskItemStatus.Completed))
                throw new BusinessRuleException("This task has completed sub-tasks, so it cannot be removed.");
            foreach (var s in subs)
            {
                s.IsActive = false;
                s.UpdatedAt = now;
                s.UpdatedBy = _user.UserId;
            }
            removedSubTasks = subs.Count;
        }
        else if (parent is not null)
        {
            var rolled = await ComputeParentProgressAsync(parent.Id, task.Id, changedProgress: null, ct);
            if (rolled.HasValue) parent.ProgressPercent = rolled.Value;
            parent.UpdatedAt = now;
            parent.UpdatedBy = _user.UserId;
        }

        task.IsActive = false;                       // soft delete: history is kept
        task.UpdatedAt = now;
        task.UpdatedBy = _user.UserId;

        _audit.Record("TaskRemoved", "TaskItem", id, Snapshot(task), new { RemovedSubTasks = removedSubTasks });
        await _repo.SaveAsync(ct);
    }

    // ---------- helpers for the screens ----------

    public async Task<AssigneeOptionsDto> AssigneeOptionsAsync(long projectId, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        await _access.GetProjectAsync(projectId, track: false, ct);   // 404 if this project is not yours

        var result = new AssigneeOptionsDto
        {
            Workers = await _repo.WorkerOptionsAsync(_user.OrganizationId, projectId, IndiaTime.Today, ct),
            Employees = await _repo.EmployeeOptionsAsync(projectId, NonEmployeeRoles, ct)
        };

        if (caps.Assign)
            result.Managers = await _repo.ManagerOptionsAsync(projectId, ManagerRoles, ct);

        return result;
    }

    public Task<TaskSummaryDto> SummaryAsync(CancellationToken ct) =>
        _repo.SummaryAsync(_access.Scope(), IndiaTime.Today, ct);

    // ---------- private rules ----------

    // The project must still be open. For a sub-task, the main task must not be under review or completed.
    // Returns the main task (tracked) for a sub-task, or null for a main task.
    private async Task<TaskItem?> LoadOpenContextAsync(TaskItem task, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(task.ProjectId, track: false, ct);
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("The project is completed, so its tasks cannot be changed.");

        if (task.ParentTaskId is null) return null;

        var parent = await _repo.GetByIdAsync(task.ParentTaskId.Value, ct);
        if (parent.Status is TaskItemStatus.UnderReview or TaskItemStatus.Completed)
            throw new BusinessRuleException("The main task is under review or completed. Return it to In progress first.");
        return parent;
    }

    // The main task's progress is the average of its active sub-tasks.
    // changedProgress = null means that sub-task is being removed. Returns null when no sub-task is left.
    private async Task<byte?> ComputeParentProgressAsync(long parentId, long changedTaskId, int? changedProgress, CancellationToken ct)
    {
        var values = await _repo.ProgressValuesAsync(parentId, changedTaskId, ct);

        if (changedProgress.HasValue) values.Add(changedProgress.Value);
        return values.Count == 0 ? null : TaskRules.Average(values);
    }

    private static void CheckAgainstParent(DateOnly due, DateOnly? start, TaskItem parent)
    {
        if (due > parent.DueDate)
            throw new BusinessRuleException(
                $"A sub-task cannot be due after its main task ({parent.DueDate:dd MMM yyyy}).");
        if (start.HasValue && parent.StartDate.HasValue && start.Value < parent.StartDate.Value)
            throw new BusinessRuleException(
                $"A sub-task cannot start before its main task ({parent.StartDate.Value:dd MMM yyyy}).");
    }

    private async Task ValidateAssigneeAsync(long projectId, long? userId, long? workerId, bool topLevel,
        long? keepUserId, long? keepWorkerId, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;

        if (userId.HasValue && workerId.HasValue)
            throw new BusinessRuleException("Choose either an employee or a worker, not both.");

        if (topLevel)
        {
            if (!userId.HasValue) throw new BusinessRuleException("A main task must be given to a manager.");
            if (userId == keepUserId) return;       // unchanged: do not re-check

            if (!await _repo.IsManagerOnProjectAsync(orgId, userId.Value, projectId, ManagerRoles, ct))
                throw new BusinessRuleException("The selected manager is not active on this project.");
            return;
        }

        if (userId.HasValue)
        {
            if (userId == keepUserId) return;

            if (!await _repo.IsEmployeeOnProjectAsync(orgId, userId.Value, projectId, NonEmployeeRoles, ct))
                throw new BusinessRuleException(
                    "Sub-tasks can only be given to employees on this project or to workers, not to managers.");
        }
        else if (workerId.HasValue)
        {
            if (workerId == keepWorkerId) return;

            if (!await _repo.IsWorkerActiveOnProjectAsync(orgId, workerId.Value, projectId, IndiaTime.Today, ct))
                throw new BusinessRuleException("The selected worker is not active on this project.");
        }
    }

    private static object Snapshot(TaskItem t) => new
    {
        t.Title,
        t.ProjectId,
        t.ParentTaskId,
        t.AssigneeUserId,
        t.AssigneeWorkerId,
        Priority = t.Priority.ToString(),
        StartDate = t.StartDate?.ToString("yyyy-MM-dd"),
        DueDate = t.DueDate.ToString("yyyy-MM-dd"),
        Status = t.Status.ToString(),
        t.ProgressPercent
    };
}