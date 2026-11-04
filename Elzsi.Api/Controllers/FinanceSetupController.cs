using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.IServices;
using Elzsi.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// Expense categories (everyone with finance.read can look; finance.manage can change)
// and approval limits (finance.manage; everyone can read their own).
[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.FinanceRead)]
public class FinanceSetupController : ControllerBase
{
    private readonly IFinanceSetupService _setup;

    public FinanceSetupController(IFinanceSetupService setup) => _setup = setup;

    // ----- categories -----

    [HttpGet("expense-categories")]
    public async Task<ActionResult<List<ExpenseCategoryDto>>> Categories([FromQuery] bool includeInactive, CancellationToken ct)
        => Ok(await _setup.CategoriesAsync(includeInactive, ct));

    [HttpPost("expense-categories")]
    [Authorize(Policy = Permissions.FinanceManage)]
    public async Task<ActionResult<ExpenseCategoryDto>> CreateCategory(SaveExpenseCategoryDto dto, CancellationToken ct)
        => Created("/api/expense-categories", await _setup.CreateCategoryAsync(dto, ct));

    [HttpPut("expense-categories/{id:long}")]
    [Authorize(Policy = Permissions.FinanceManage)]
    public async Task<ActionResult<ExpenseCategoryDto>> UpdateCategory(long id, SaveExpenseCategoryDto dto, CancellationToken ct)
        => Ok(await _setup.UpdateCategoryAsync(id, dto, ct));

    [HttpPost("expense-categories/{id:long}/deactivate")]
    [Authorize(Policy = Permissions.FinanceManage)]
    public async Task<IActionResult> DeactivateCategory(long id, CancellationToken ct)
    {
        await _setup.SetCategoryActiveAsync(id, false, ct);
        return NoContent();
    }

    [HttpPost("expense-categories/{id:long}/activate")]
    [Authorize(Policy = Permissions.FinanceManage)]
    public async Task<IActionResult> ActivateCategory(long id, CancellationToken ct)
    {
        await _setup.SetCategoryActiveAsync(id, true, ct);
        return NoContent();
    }

    // ----- approval limits -----

    [HttpGet("approval-limits")]
    [Authorize(Policy = Permissions.FinanceManage)]
    public async Task<ActionResult<List<ApprovalLimitDto>>> Limits(CancellationToken ct)
        => Ok(await _setup.LimitsAsync(ct));

    // Must stay above {userId:long}, so "me" is not read as an id.
    [HttpGet("approval-limits/me")]
    public async Task<ActionResult<MyApprovalDto>> Mine(CancellationToken ct)
        => Ok(await _setup.MyApprovalAsync(ct));

    [HttpPut("approval-limits/{userId:long}")]
    [Authorize(Policy = Permissions.FinanceManage)]
    public async Task<ActionResult<ApprovalLimitDto>> SetLimit(long userId, SetApprovalLimitDto dto, CancellationToken ct)
        => Ok(await _setup.SetLimitAsync(userId, dto, ct));

    [HttpDelete("approval-limits/{userId:long}")]
    [Authorize(Policy = Permissions.FinanceManage)]
    public async Task<IActionResult> RemoveLimit(long userId, CancellationToken ct)
    {
        await _setup.RemoveLimitAsync(userId, ct);
        return NoContent();
    }
}