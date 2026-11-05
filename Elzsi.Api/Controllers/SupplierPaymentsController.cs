using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// Payments are for people with finance.pay (the admin). Managers get 403.
[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.FinancePay)]
public class SupplierPaymentsController : ControllerBase
{
    private readonly ISupplierPaymentService _payments;

    public SupplierPaymentsController(ISupplierPaymentService payments) => _payments = payments;

    [HttpGet("supplier-payments")]
    public async Task<ActionResult<PagedResult<SupplierPaymentDto>>> List([FromQuery] SupplierPaymentListQuery q, CancellationToken ct)
        => Ok(await _payments.ListAsync(q, ct));

    [HttpGet("supplier-payments/{id:long}")]
    public async Task<ActionResult<SupplierPaymentDto>> Get(long id, CancellationToken ct)
        => Ok(await _payments.GetAsync(id, ct));

    // 201 for a new payment, 200 when the same request key was already posted.
    [HttpPost("supplier-bills/{billId:long}/payments")]
    public async Task<ActionResult<SupplierPaymentDto>> Create(long billId, CreateSupplierPaymentDto dto, CancellationToken ct)
    {
        var result = await _payments.CreateAsync(billId, dto, ct);
        return result.Created
            ? CreatedAtAction(nameof(Get), new { id = result.Payment.Id }, result.Payment)
            : Ok(result.Payment);
    }

    [HttpPost("supplier-payments/{id:long}/cancel")]
    public async Task<ActionResult<SupplierPaymentDto>> Cancel(long id, CancelSupplierPaymentDto dto, CancellationToken ct)
        => Ok(await _payments.CancelAsync(id, dto, ct));
}