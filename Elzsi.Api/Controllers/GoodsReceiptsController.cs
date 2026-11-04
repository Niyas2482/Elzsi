using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// purchasing.read gets you in. Receiving goods needs purchasing.receive; cancelling a receipt needs purchasing.approve.
[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.PurchasingRead)]
public class GoodsReceiptsController : ControllerBase
{
    private readonly IGoodsReceiptService _receipts;

    public GoodsReceiptsController(IGoodsReceiptService receipts) => _receipts = receipts;

    [HttpGet("goods-receipts")]
    public async Task<ActionResult<PagedResult<GoodsReceiptDto>>> List([FromQuery] GoodsReceiptListQuery q, CancellationToken ct)
        => Ok(await _receipts.ListAsync(q, ct));

    [HttpGet("goods-receipts/{id:long}")]
    public async Task<ActionResult<GoodsReceiptDto>> Get(long id, CancellationToken ct)
        => Ok(await _receipts.GetAsync(id, ct));

    // 201 for a new receipt, 200 when the same request key was already posted.
    [HttpPost("purchase-orders/{orderId:long}/goods-receipts")]
    [Authorize(Policy = Permissions.PurchasingReceive)]
    public async Task<ActionResult<GoodsReceiptDto>> Create(long orderId, CreateGoodsReceiptDto dto, CancellationToken ct)
    {
        var result = await _receipts.CreateAsync(orderId, dto, ct);
        return result.Created
            ? CreatedAtAction(nameof(Get), new { id = result.Receipt.Id }, result.Receipt)
            : Ok(result.Receipt);
    }

    [HttpPost("goods-receipts/{id:long}/cancel")]
    [Authorize(Policy = Permissions.PurchasingApprove)]
    public async Task<ActionResult<GoodsReceiptDto>> Cancel(long id, CancelGoodsReceiptDto dto, CancellationToken ct)
        => Ok(await _receipts.CancelAsync(id, dto, ct));
}