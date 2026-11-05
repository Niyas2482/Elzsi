using Elzsi.Api.DTOs.Workers;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface ITradeRepository
{
    Task<List<TradeDto>> ListAsync(long orgId, bool includeInactive, CancellationToken ct);
    Task<WorkerTrade?> GetAsync(long id, long orgId, CancellationToken ct);
    Task<bool> NameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct);
    Task<int> WorkerCountAsync(long tradeId, CancellationToken ct);
    Task<bool> HasWorkersAsync(long tradeId, CancellationToken ct);
    void Add(WorkerTrade trade);
    Task SaveAsync(CancellationToken ct);
}