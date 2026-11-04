using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// finance.read gets you in. The service then checks who the author is, the approval limit and the project scope.
[ApiController]
[Route("api/expenses")]
[Authorize(Policy = Permissions.FinanceRead)]
public class ExpensesController : ControllerBase
{
    private readonly IExpenseService _expenses;

    public ExpensesController(IExpenseService expenses) => _expenses = expenses;

    [HttpGet]
    public async Task<ActionResult<PagedResult<ExpenseDto>>> List([FromQuery] ExpenseListQuery q, CancellationToken ct)
        => Ok(await _expenses.ListAsync(q, ct));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ExpenseDto>> Get(long id, CancellationToken ct)
        => Ok(await _expenses.GetAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.FinanceRequest)]
    public async Task<ActionResult<ExpenseDto>> Create(CreateExpenseDto dto, CancellationToken ct)
    {
        var created = await _expenses.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Permissions.FinanceRequest)]
    public async Task<ActionResult<ExpenseDto>> Update(long id, UpdateExpenseDto dto, CancellationToken ct)
        => Ok(await _expenses.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/submit")]
    [Authorize(Policy = Permissions.FinanceRequest)]
    public async Task<ActionResult<ExpenseDto>> Submit(long id, CancellationToken ct)
        => Ok(await _expenses.SubmitAsync(id, ct));

    [HttpPost("{id:long}/approve")]
    [Authorize(Policy = Permissions.FinanceApprove)]
    public async Task<ActionResult<ExpenseDto>> Approve(long id, ApproveExpenseDto dto, CancellationToken ct)
        => Ok(await _expenses.ApproveAsync(id, dto, ct));

    [HttpPost("{id:long}/reject")]
    [Authorize(Policy = Permissions.FinanceApprove)]
    public async Task<ActionResult<ExpenseDto>> Reject(long id, RejectExpenseDto dto, CancellationToken ct)
        => Ok(await _expenses.RejectAsync(id, dto, ct));

    [HttpPost("{id:long}/reopen")]
    [Authorize(Policy = Permissions.FinanceRequest)]
    public async Task<ActionResult<ExpenseDto>> Reopen(long id, CancellationToken ct)
        => Ok(await _expenses.ReopenAsync(id, ct));

    [HttpPost("{id:long}/cancel")]
    [Authorize(Policy = Permissions.FinanceRequest)]
    public async Task<ActionResult<ExpenseDto>> Cancel(long id, CancelExpenseDto dto, CancellationToken ct)
        => Ok(await _expenses.CancelAsync(id, dto, ct));

    [HttpDelete("{id:long}")]
    [Authorize(Policy = Permissions.FinanceRequest)]
    public async Task<IActionResult> Discard(long id, CancellationToken ct)
    {
        await _expenses.DiscardAsync(id, ct);
        return NoContent();
    }
}