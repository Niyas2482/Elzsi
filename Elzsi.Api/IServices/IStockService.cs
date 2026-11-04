using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Inventory;

namespace Elzsi.Api.IServices;

// Created = false means the same request key was sent before, and the earlier movement is returned.
public sealed record MovementResult(StockMovementDto Movement, bool Created);

public interface IStockService
{
    Task<PagedResult<StockBalanceDto>> BalancesAsync(BalanceListQuery q, CancellationToken ct);
    Task<PagedResult<StockMovementDto>> MovementsAsync(MovementListQuery q, CancellationToken ct);
    Task<StockMovementDto> GetMovementAsync(long id, CancellationToken ct);
    Task<MovementResult> CreateAsync(CreateMovementDto dto, CancellationToken ct);
    Task<StockMovementDto> ReverseAsync(long id, ReverseMovementDto dto, CancellationToken ct);
    Task<CountResultDto> CountAsync(StockCountDto dto, CancellationToken ct);
}