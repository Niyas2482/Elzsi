using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// Client invoices are for finance.manage only.
[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.FinanceManage)]
public class ClientInvoicesController : ControllerBase
{
    private readonly IClientInvoiceService _service;

    public ClientInvoicesController(IClientInvoiceService service) => _service = service;

    [HttpGet("client-invoices")]
    public async Task<ActionResult<PagedResult<ClientInvoiceDto>>> List([FromQuery] ClientInvoiceListQuery q, CancellationToken ct)
        => Ok(await _service.ListAsync(q, ct));

    // Must stay above {id:long}.
    [HttpGet("client-invoices/receivables")]
    public async Task<ActionResult<ReceivablesDto>> Receivables(CancellationToken ct)
        => Ok(await _service.ReceivablesAsync(ct));

    [HttpGet("client-invoices/{id:long}")]
    public async Task<ActionResult<ClientInvoiceDto>> Get(long id, CancellationToken ct)
        => Ok(await _service.GetAsync(id, ct));

    [HttpGet("projects/{projectId:long}/invoicing-summary")]
    public async Task<ActionResult<ProjectInvoicingSummaryDto>> Summary(long projectId, CancellationToken ct)
        => Ok(await _service.ProjectSummaryAsync(projectId, ct));

    [HttpPost("client-invoices")]
    public async Task<ActionResult<ClientInvoiceDto>> Create(CreateClientInvoiceDto dto, CancellationToken ct)
    {
        var created = await _service.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("client-invoices/{id:long}")]
    public async Task<ActionResult<ClientInvoiceDto>> Update(long id, UpdateClientInvoiceDto dto, CancellationToken ct)
        => Ok(await _service.UpdateAsync(id, dto, ct));

    [HttpPost("client-invoices/{id:long}/post")]
    public async Task<ActionResult<ClientInvoiceDto>> Post(long id, CancellationToken ct)
        => Ok(await _service.PostAsync(id, ct));

    [HttpPost("client-invoices/{id:long}/cancel")]
    public async Task<ActionResult<ClientInvoiceDto>> Cancel(long id, CancelClientInvoiceDto dto, CancellationToken ct)
        => Ok(await _service.CancelAsync(id, dto, ct));

    [HttpDelete("client-invoices/{id:long}")]
    public async Task<IActionResult> Discard(long id, CancellationToken ct)
    {
        await _service.DiscardAsync(id, ct);
        return NoContent();
    }

    // Client receipts live under client-invoices.
    [HttpGet("client-receipts")]
    public async Task<ActionResult<PagedResult<ClientReceiptDto>>> ListReceipts([FromQuery] ClientReceiptListQuery q, CancellationToken ct)
        => Ok(await _service.ListReceiptsAsync(q, ct));

    [HttpPost("client-invoices/{invoiceId:long}/receipts")]
    public async Task<ActionResult<ClientReceiptDto>> Receive(long invoiceId, CreateClientReceiptDto dto, CancellationToken ct)
    {
        var result = await _service.ReceiveAsync(invoiceId, dto, ct);
        return result.Created
            ? StatusCode(201, result.Receipt)
            : Ok(result.Receipt);
    }

    [HttpPost("client-receipts/{id:long}/cancel")]
    public async Task<ActionResult<ClientReceiptDto>> CancelReceipt(long id, CancelClientReceiptDto dto, CancellationToken ct)
        => Ok(await _service.CancelReceiptAsync(id, dto, ct));
}