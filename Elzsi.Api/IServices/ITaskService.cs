using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Tasks;

namespace Elzsi.Api.IServices;

public interface ITaskService
{
    Task<PagedResult<TaskDto>> ListAsync(TaskListQuery q, CancellationToken ct);
    Task<TaskDto> GetAsync(long id, CancellationToken ct);
    Task<List<TaskDto>> SubTasksAsync(long id, CancellationToken ct);
    Task<TaskDto> CreateAsync(CreateTaskDto dto, CancellationToken ct);
    Task<TaskDto> UpdateAsync(long id, UpdateTaskDto dto, CancellationToken ct);
    Task<TaskDto> ChangeStatusAsync(long id, ChangeTaskStatusDto dto, CancellationToken ct);
    Task<TaskDto> UpdateProgressAsync(long id, UpdateTaskProgressDto dto, CancellationToken ct);
    Task DeleteAsync(long id, CancellationToken ct);
    Task<AssigneeOptionsDto> AssigneeOptionsAsync(long projectId, CancellationToken ct);
    Task<TaskSummaryDto> SummaryAsync(CancellationToken ct);
}