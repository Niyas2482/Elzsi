using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// Prices from competing suppliers are only for people with purchasing.manage.
[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.PurchasingManage)]
public class QuotationsController : ControllerBase
{
    private readonly IQuotationService _quotations;

    public QuotationsController(IQuotationService quotations) => _quotations = quotations;

    [HttpGet("purchase-requests/{requestId:long}/quotations")]
    public async Task<ActionResult<List<QuotationDto>>> List(long requestId, CancellationToken ct)
        => Ok(await _quotations.ListAsync(requestId, ct));

    [HttpGet("purchase-requests/{requestId:long}/comparison")]
    public async Task<ActionResult<ComparisonDto>> Compare(long requestId, CancellationToken ct)
        => Ok(await _quotations.CompareAsync(requestId, ct));

    [HttpPost("purchase-requests/{requestId:long}/quotations")]
    public async Task<ActionResult<QuotationDto>> Create(long requestId, CreateQuotationDto dto, CancellationToken ct)
    {
        var created = await _quotations.CreateAsync(requestId, dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet("quotations/{id:long}")]
    public async Task<ActionResult<QuotationDto>> Get(long id, CancellationToken ct)
        => Ok(await _quotations.GetAsync(id, ct));

    [HttpPut("quotations/{id:long}")]
    public async Task<ActionResult<QuotationDto>> Update(long id, UpdateQuotationDto dto, CancellationToken ct)
        => Ok(await _quotations.UpdateAsync(id, dto, ct));

    [HttpPost("quotations/{id:long}/select")]
    public async Task<ActionResult<QuotationDto>> Select(long id, CancellationToken ct)
        => Ok(await _quotations.SelectAsync(id, ct));

    [HttpPost("quotations/{id:long}/unselect")]
    public async Task<ActionResult<QuotationDto>> Unselect(long id, CancellationToken ct)
        => Ok(await _quotations.UnselectAsync(id, ct));

    [HttpDelete("quotations/{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await _quotations.DeleteAsync(id, ct);
        return NoContent();
    }
}