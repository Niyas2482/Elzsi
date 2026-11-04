using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Workers;

namespace Elzsi.Api.IServices;

public interface IWorkerService
{
    Task<PagedResult<WorkerDto>> ListAsync(WorkerListQuery q, CancellationToken ct);
    Task<WorkerDto> GetAsync(long id, CancellationToken ct);
    Task<WorkerDto> CreateAsync(CreateWorkerDto dto, CancellationToken ct);
    Task<WorkerDto> UpdateAsync(long id, UpdateWorkerDto dto, CancellationToken ct);
    Task<WorkerDto> ChangeStatusAsync(long id, ChangeWorkerStatusDto dto, CancellationToken ct);
    Task<List<AssignmentDto>> ListAssignmentsAsync(long id, CancellationToken ct);
    Task AddAssignmentAsync(long id, AddAssignmentDto dto, CancellationToken ct);
    Task EndAssignmentAsync(long id, long assignmentId, EndAssignmentDto dto, CancellationToken ct);
}