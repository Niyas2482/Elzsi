using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Workers;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IWorkerRepository
{
    // ---- reads (all scoped) ----
    Task<PagedResult<WorkerDto>> SearchAsync(DataScope scope, DateOnly today, WorkerListQuery q, CancellationToken ct);
    Task<WorkerDto?> GetDtoAsync(long id, DataScope scope, DateOnly today, CancellationToken ct);
    Task<Worker?> GetEntityAsync(long id, DataScope scope, DateOnly today, bool track, CancellationToken ct);
    Task<bool> ExistsAsync(long id, DataScope scope, DateOnly today, CancellationToken ct);
    Task<List<AssignmentDto>> AssignmentsAsync(long workerId, DataScope scope, DateOnly today, CancellationToken ct);

    // ---- checks and assignment helpers ----
    Task<bool> TradeUsableAsync(long orgId, long tradeId, long? keepTradeId, CancellationToken ct);
    Task<List<WorkerProjectAssignment>> OpenAssignmentsAsync(long workerId, DateOnly leaving, CancellationToken ct);
    Task<bool> HasOpenAssignmentsOutsideAsync(long workerId, DateOnly leaving, IQueryable<long> projectIds, CancellationToken ct);
    Task<bool> OverlapExistsAsync(long workerId, long projectId, DateOnly from, DateOnly? to, CancellationToken ct);
    Task<WorkerProjectAssignment?> GetAssignmentAsync(long assignmentId, long workerId, long orgId, CancellationToken ct);

    // ---- writes ----
    void Add(Worker worker);
    void AddAssignment(WorkerProjectAssignment assignment);
    void SetOriginalRowVersion(Worker worker, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}