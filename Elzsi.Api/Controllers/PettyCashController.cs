using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/petty-cash")]
[Authorize(Policy = Permissions.PettyCashRead)]
public class PettyCashController : ControllerBase
{
    private readonly IPettyCashService _svc;
    public PettyCashController(IPettyCashService svc) => _svc = svc;

    [HttpGet("accounts")]
    public async Task<ActionResult<PagedResult<PettyCashAccountDto>>> List(
        [FromQuery] PettyCashAccountListQuery q, CancellationToken ct)
        => Ok(await _svc.ListAccountsAsync(q, ct));

    [HttpGet("accounts/{id:long}")]
    public async Task<ActionResult<PettyCashLedgerDto>> Ledger(long id, CancellationToken ct)
        => Ok(await _svc.GetLedgerAsync(id, ct));

    [HttpPost("accounts")]
    [Authorize(Policy = Permissions.PettyCashManage)]
    public async Task<ActionResult<PettyCashAccountDto>> Create(
        CreatePettyCashAccountDto dto, CancellationToken ct)
    {
        var created = await _svc.CreateAccountAsync(dto, ct);
        return CreatedAtAction(nameof(Ledger), new { id = created.Id }, created);
    }

    [HttpPut("accounts/{id:long}")]
    [Authorize(Policy = Permissions.PettyCashManage)]
    public async Task<ActionResult<PettyCashAccountDto>> Update(
        long id, UpdatePettyCashAccountDto dto, CancellationToken ct)
        => Ok(await _svc.UpdateAccountAsync(id, dto, ct));

    [HttpPost("accounts/{id:long}/fund")]
    [Authorize(Policy = Permissions.PettyCashManage)]
    public async Task<ActionResult<PettyCashTransactionDto>> Fund(
        long id, AddFundingDto dto, CancellationToken ct)
        => Ok(await _svc.AddFundingAsync(id, dto, ct));

    [HttpPost("accounts/{id:long}/expense")]
    [Authorize(Policy = Permissions.PettyCashWrite)]
    public async Task<ActionResult<PettyCashTransactionDto>> Expense(
        long id, AddExpenseDto dto, CancellationToken ct)
        => Ok(await _svc.AddExpenseAsync(id, dto, ct));

    [HttpPost("accounts/{id:long}/replenish")]
    [Authorize(Policy = Permissions.PettyCashWrite)]
    public async Task<ActionResult<PettyCashTransactionDto>> Replenish(
        long id, RequestReplenishmentDto dto, CancellationToken ct)
        => Ok(await _svc.RequestReplenishmentAsync(id, dto, ct));

    [HttpPost("transactions/{txId:long}/decide")]
    [Authorize(Policy = Permissions.PettyCashManage)]
    public async Task<ActionResult<PettyCashTransactionDto>> Decide(
        long txId, DecideReplenishmentDto dto, CancellationToken ct)
        => Ok(await _svc.DecideReplenishmentAsync(txId, dto, ct));
}