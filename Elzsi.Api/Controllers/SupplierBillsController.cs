using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// Supplier bills are for people with finance.manage (the admin). Managers get 403.
[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.FinanceManage)]
public class SupplierBillsController : ControllerBase
{
    private readonly ISupplierBillService _bills;

    public SupplierBillsController(ISupplierBillService bills) => _bills = bills;

    [HttpGet("supplier-bills")]
    public async Task<ActionResult<PagedResult<SupplierBillDto>>> List([FromQuery] SupplierBillListQuery q, CancellationToken ct)
        => Ok(await _bills.ListAsync(q, ct));

    // Must stay above {id:long}, so "payables" is not read as an id.
    [HttpGet("supplier-bills/payables")]
    public async Task<ActionResult<PayablesDto>> Payables(CancellationToken ct)
        => Ok(await _bills.PayablesAsync(ct));

    [HttpGet("supplier-bills/{id:long}")]
    public async Task<ActionResult<SupplierBillDto>> Get(long id, CancellationToken ct)
        => Ok(await _bills.GetAsync(id, ct));

    // What can still be billed on an order.
    [HttpGet("purchase-orders/{orderId:long}/billable-lines")]
    public async Task<ActionResult<List<BillableLineDto>>> Billable(long orderId, CancellationToken ct)
        => Ok(await _bills.BillableAsync(orderId, ct));

    [HttpPost("purchase-orders/{orderId:long}/supplier-bills")]
    public async Task<ActionResult<SupplierBillDto>> Create(long orderId, CreateSupplierBillDto dto, CancellationToken ct)
    {
        var created = await _bills.CreateAsync(orderId, dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("supplier-bills/{id:long}")]
    public async Task<ActionResult<SupplierBillDto>> Update(long id, UpdateSupplierBillDto dto, CancellationToken ct)
        => Ok(await _bills.UpdateAsync(id, dto, ct));

    [HttpPost("supplier-bills/{id:long}/post")]
    public async Task<ActionResult<SupplierBillDto>> Post(long id, CancellationToken ct)
        => Ok(await _bills.PostAsync(id, ct));

    [HttpPost("supplier-bills/{id:long}/cancel")]
    public async Task<ActionResult<SupplierBillDto>> Cancel(long id, CancelSupplierBillDto dto, CancellationToken ct)
        => Ok(await _bills.CancelAsync(id, dto, ct));

    [HttpDelete("supplier-bills/{id:long}")]
    public async Task<IActionResult> Discard(long id, CancellationToken ct)
    {
        await _bills.DiscardAsync(id, ct);
        return NoContent();
    }
}