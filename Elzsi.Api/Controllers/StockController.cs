using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// inventory.read gets you in. Posting needs inventory.write; counting and reversing need inventory.adjust.
[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.InventoryRead)]
public class StockController : ControllerBase
{
    private readonly IStockService _stock;

    public StockController(IStockService stock) => _stock = stock;

    [HttpGet("stock-balances")]
    public async Task<ActionResult<PagedResult<StockBalanceDto>>> Balances([FromQuery] BalanceListQuery q, CancellationToken ct)
        => Ok(await _stock.BalancesAsync(q, ct));

    [HttpGet("stock-movements")]
    public async Task<ActionResult<PagedResult<StockMovementDto>>> Movements([FromQuery] MovementListQuery q, CancellationToken ct)
        => Ok(await _stock.MovementsAsync(q, ct));

    [HttpGet("stock-movements/{id:long}")]
    public async Task<ActionResult<StockMovementDto>> GetMovement(long id, CancellationToken ct)
        => Ok(await _stock.GetMovementAsync(id, ct));

    // 201 for a new movement, 200 when the same request key was already posted.
    [HttpPost("stock-movements")]
    [Authorize(Policy = Permissions.InventoryWrite)]
    public async Task<ActionResult<StockMovementDto>> Post(CreateMovementDto dto, CancellationToken ct)
    {
        var result = await _stock.CreateAsync(dto, ct);
        return result.Created
            ? CreatedAtAction(nameof(GetMovement), new { id = result.Movement.Id }, result.Movement)
            : Ok(result.Movement);
    }

    [HttpPost("stock-movements/{id:long}/reverse")]
    [Authorize(Policy = Permissions.InventoryAdjust)]
    public async Task<ActionResult<StockMovementDto>> Reverse(long id, ReverseMovementDto dto, CancellationToken ct)
    {
        var reversal = await _stock.ReverseAsync(id, dto, ct);
        return CreatedAtAction(nameof(GetMovement), new { id = reversal.Id }, reversal);
    }

    // 201 when a difference was posted, 200 when the count matched the system.
    [HttpPost("stock-counts")]
    [Authorize(Policy = Permissions.InventoryAdjust)]
    public async Task<ActionResult<CountResultDto>> Count(StockCountDto dto, CancellationToken ct)
    {
        var result = await _stock.CountAsync(dto, ct);
        return result.NoDifference ? Ok(result) : Created("/api/stock-movements", result);
    }
}