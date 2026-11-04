using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Tasks;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface ITaskRepository
{
    // ---- reads (all scoped) ----
    Task<PagedResult<TaskDto>> SearchAsync(DataScope scope, DateOnly today, TaskListQuery q, CancellationToken ct);
    Task<TaskDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<List<TaskDto>> SubTasksAsync(long parentId, DataScope scope, CancellationToken ct);
    Task<bool> TopLevelExistsAsync(long id, DataScope scope, CancellationToken ct);
    Task<TaskItem?> GetEntityAsync(long id, DataScope scope, CancellationToken ct);
    Task<TaskSummaryDto> SummaryAsync(DataScope scope, DateOnly today, CancellationToken ct);

    // ---- tree helpers ----
    Task<TaskItem> GetByIdAsync(long id, CancellationToken ct);
    Task<List<TaskItemStatus>> SubStatusesAsync(long taskId, CancellationToken ct);
    Task<DateOnly?> LatestSubDueAsync(long taskId, CancellationToken ct);
    Task<bool> HasActiveSubTasksAsync(long taskId, CancellationToken ct);
    Task<List<TaskItem>> ActiveSubTasksAsync(long taskId, CancellationToken ct);
    Task<List<int>> ProgressValuesAsync(long parentId, long excludeTaskId, CancellationToken ct);

    // ---- assignee lists and checks ----
    Task<List<TaskOptionDto>> WorkerOptionsAsync(long orgId, long projectId, DateOnly today, CancellationToken ct);
    Task<List<TaskOptionDto>> EmployeeOptionsAsync(long projectId, string[] nonEmployeeRoles, CancellationToken ct);
    Task<List<TaskOptionDto>> ManagerOptionsAsync(long projectId, string[] managerRoles, CancellationToken ct);
    Task<bool> IsManagerOnProjectAsync(long orgId, long userId, long projectId, string[] managerRoles, CancellationToken ct);
    Task<bool> IsEmployeeOnProjectAsync(long orgId, long userId, long projectId, string[] nonEmployeeRoles, CancellationToken ct);
    Task<bool> IsWorkerActiveOnProjectAsync(long orgId, long workerId, long projectId, DateOnly today, CancellationToken ct);

    // ---- writes ----
    void Add(TaskItem task);
    void SetOriginalRowVersion(TaskItem task, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}