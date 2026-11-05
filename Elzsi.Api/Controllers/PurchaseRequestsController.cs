using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// purchasing.read gets you in. The service then checks who the author is, the project scope and the rules.
[ApiController]
[Route("api/purchase-requests")]
[Authorize(Policy = Permissions.PurchasingRead)]
public class PurchaseRequestsController : ControllerBase
{
    private readonly IPurchaseRequestService _requests;

    public PurchaseRequestsController(IPurchaseRequestService requests) => _requests = requests;

    [HttpGet]
    public async Task<ActionResult<PagedResult<PurchaseRequestDto>>> List([FromQuery] PurchaseRequestListQuery q, CancellationToken ct)
        => Ok(await _requests.ListAsync(q, ct));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<PurchaseRequestDto>> Get(long id, CancellationToken ct)
        => Ok(await _requests.GetAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.PurchasingRequest)]
    public async Task<ActionResult<PurchaseRequestDto>> Create(CreatePurchaseRequestDto dto, CancellationToken ct)
    {
        var created = await _requests.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Permissions.PurchasingRequest)]
    public async Task<ActionResult<PurchaseRequestDto>> Update(long id, UpdatePurchaseRequestDto dto, CancellationToken ct)
        => Ok(await _requests.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/submit")]
    [Authorize(Policy = Permissions.PurchasingRequest)]
    public async Task<ActionResult<PurchaseRequestDto>> Submit(long id, CancellationToken ct)
        => Ok(await _requests.SubmitAsync(id, ct));

    [HttpPost("{id:long}/approve")]
    [Authorize(Policy = Permissions.PurchasingApprove)]
    public async Task<ActionResult<PurchaseRequestDto>> Approve(long id, DecidePurchaseRequestDto dto, CancellationToken ct)
        => Ok(await _requests.ApproveAsync(id, dto, ct));

    [HttpPost("{id:long}/reject")]
    [Authorize(Policy = Permissions.PurchasingApprove)]
    public async Task<ActionResult<PurchaseRequestDto>> Reject(long id, RejectPurchaseRequestDto dto, CancellationToken ct)
        => Ok(await _requests.RejectAsync(id, dto, ct));

    [HttpPost("{id:long}/reopen")]
    [Authorize(Policy = Permissions.PurchasingRequest)]
    public async Task<ActionResult<PurchaseRequestDto>> Reopen(long id, CancellationToken ct)
        => Ok(await _requests.ReopenAsync(id, ct));

    [HttpPost("{id:long}/cancel")]
    [Authorize(Policy = Permissions.PurchasingRequest)]
    public async Task<ActionResult<PurchaseRequestDto>> Cancel(long id, CancelPurchaseRequestDto dto, CancellationToken ct)
        => Ok(await _requests.CancelAsync(id, dto, ct));

    [HttpDelete("{id:long}")]
    [Authorize(Policy = Permissions.PurchasingRequest)]
    public async Task<IActionResult> Discard(long id, CancellationToken ct)
    {
        await _requests.DiscardAsync(id, ct);
        return NoContent();
    }
}