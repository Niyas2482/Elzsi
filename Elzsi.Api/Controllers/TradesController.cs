using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Workers;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/worker-trades")]
[Authorize]
public class TradesController : ControllerBase
{
    private readonly ITradeService _trades;

    public TradesController(ITradeService trades) => _trades = trades;

    [HttpGet]
    [Authorize(Policy = Permissions.WorkersRead)]
    public async Task<ActionResult<List<TradeDto>>> List([FromQuery] bool includeInactive, CancellationToken ct)
        => Ok(await _trades.ListAsync(includeInactive, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.TradesManage)]
    public async Task<ActionResult<TradeDto>> Create(SaveTradeDto dto, CancellationToken ct)
        => Created("/api/worker-trades", await _trades.CreateAsync(dto, ct));

    [HttpPut("{id:long}")]
    [Authorize(Policy = Permissions.TradesManage)]
    public async Task<ActionResult<TradeDto>> Update(long id, SaveTradeDto dto, CancellationToken ct)
        => Ok(await _trades.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/deactivate")]
    [Authorize(Policy = Permissions.TradesManage)]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct)
    {
        await _trades.SetActiveAsync(id, false, ct);
        return NoContent();
    }

    [HttpPost("{id:long}/activate")]
    [Authorize(Policy = Permissions.TradesManage)]
    public async Task<IActionResult> Activate(long id, CancellationToken ct)
    {
        await _trades.SetActiveAsync(id, true, ct);
        return NoContent();
    }
}