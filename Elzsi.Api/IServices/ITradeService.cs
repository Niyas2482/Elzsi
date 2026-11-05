using Elzsi.Api.DTOs.Workers;

namespace Elzsi.Api.IServices;

public interface ITradeService
{
    Task<List<TradeDto>> ListAsync(bool includeInactive, CancellationToken ct);
    Task<TradeDto> CreateAsync(SaveTradeDto dto, CancellationToken ct);
    Task<TradeDto> UpdateAsync(long id, SaveTradeDto dto, CancellationToken ct);
    Task SetActiveAsync(long id, bool active, CancellationToken ct);
}