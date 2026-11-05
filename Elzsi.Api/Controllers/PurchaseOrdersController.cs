using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// purchasing.read gets you in. Creating and editing needs purchasing.manage; approving, closing and cancelling need purchasing.approve.
[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.PurchasingRead)]
public class PurchaseOrdersController : ControllerBase
{
    private readonly IPurchaseOrderService _orders;

    public PurchaseOrdersController(IPurchaseOrderService orders) => _orders = orders;

    [HttpGet("purchase-orders")]
    public async Task<ActionResult<PagedResult<PurchaseOrderDto>>> List([FromQuery] PurchaseOrderListQuery q, CancellationToken ct)
        => Ok(await _orders.ListAsync(q, ct));

    [HttpGet("purchase-orders/{id:long}")]
    public async Task<ActionResult<PurchaseOrderDto>> Get(long id, CancellationToken ct)
        => Ok(await _orders.GetAsync(id, ct));

    // What is still free to order on a request.
    [HttpGet("purchase-requests/{requestId:long}/remaining")]
    [Authorize(Policy = Permissions.PurchasingManage)]
    public async Task<ActionResult<List<OrderingLineDto>>> Remaining(long requestId, CancellationToken ct)
        => Ok(await _orders.RemainingAsync(requestId, ct));

    [HttpPost("purchase-requests/{requestId:long}/purchase-orders")]
    [Authorize(Policy = Permissions.PurchasingManage)]
    public async Task<ActionResult<PurchaseOrderDto>> Create(long requestId, CreatePurchaseOrderDto dto, CancellationToken ct)
    {
        var created = await _orders.CreateAsync(requestId, dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("purchase-orders/{id:long}")]
    [Authorize(Policy = Permissions.PurchasingManage)]
    public async Task<ActionResult<PurchaseOrderDto>> Update(long id, UpdatePurchaseOrderDto dto, CancellationToken ct)
        => Ok(await _orders.UpdateAsync(id, dto, ct));

    [HttpPost("purchase-orders/{id:long}/approve")]
    [Authorize(Policy = Permissions.PurchasingApprove)]
    public async Task<ActionResult<PurchaseOrderDto>> Approve(long id, CancellationToken ct)
        => Ok(await _orders.ApproveAsync(id, ct));

    [HttpPost("purchase-orders/{id:long}/close")]
    [Authorize(Policy = Permissions.PurchasingApprove)]
    public async Task<ActionResult<PurchaseOrderDto>> Close(long id, ClosePurchaseOrderDto dto, CancellationToken ct)
        => Ok(await _orders.CloseAsync(id, dto, ct));

    [HttpPost("purchase-orders/{id:long}/cancel")]
    [Authorize(Policy = Permissions.PurchasingApprove)]
    public async Task<ActionResult<PurchaseOrderDto>> Cancel(long id, CancelPurchaseOrderDto dto, CancellationToken ct)
        => Ok(await _orders.CancelAsync(id, dto, ct));

    [HttpDelete("purchase-orders/{id:long}")]
    [Authorize(Policy = Permissions.PurchasingManage)]
    public async Task<IActionResult> Discard(long id, CancellationToken ct)
    {
        await _orders.DiscardAsync(id, ct);
        return NoContent();
    }
}