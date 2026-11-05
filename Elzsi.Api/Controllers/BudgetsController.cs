using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// finance.read gets you in (the service limits it to your projects). Changing a budget needs finance.manage.
[ApiController]
[Route("api/projects/{projectId:long}/budget")]
[Authorize(Policy = Permissions.FinanceRead)]
public class BudgetsController : ControllerBase
{
    private readonly IBudgetService _budgets;

    public BudgetsController(IBudgetService budgets) => _budgets = budgets;

    [HttpGet]
    public async Task<ActionResult<BudgetSummaryDto>> Get(long projectId, CancellationToken ct)
        => Ok(await _budgets.GetAsync(projectId, ct));

    [HttpGet("revisions")]
    public async Task<ActionResult<List<BudgetRevisionDto>>> Revisions(long projectId, CancellationToken ct)
        => Ok(await _budgets.RevisionsAsync(projectId, ct));

    [HttpPut("{categoryId:long}")]
    [Authorize(Policy = Permissions.FinanceManage)]
    public async Task<ActionResult<BudgetSummaryDto>> Set(long projectId, long categoryId, SetBudgetDto dto, CancellationToken ct)
        => Ok(await _budgets.SetAsync(projectId, categoryId, dto, ct));
}