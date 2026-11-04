using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.SiteReports;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// Every endpoint needs sitereports.read to get in. The service then checks sitereports.write
// or sitereports.review for each action, who the author is, and the user's project scope.
[ApiController]
[Route("api/site-reports")]
[Authorize(Policy = Permissions.SiteReportsRead)]
public class SiteReportsController : ControllerBase
{
    private readonly ISiteReportService _reports;

    public SiteReportsController(ISiteReportService reports) => _reports = reports;

    [HttpGet]
    public async Task<ActionResult<PagedResult<SiteReportDto>>> List([FromQuery] SiteReportListQuery q, CancellationToken ct)
        => Ok(await _reports.ListAsync(q, ct));

    [HttpGet("workforce-suggestion")]
    public async Task<ActionResult<WorkforceSuggestionDto>> Suggestion([FromQuery] WorkforceSuggestionQuery q, CancellationToken ct)
        => Ok(await _reports.WorkforceSuggestionAsync(q, ct));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<SiteReportDto>> Get(long id, CancellationToken ct)
        => Ok(await _reports.GetAsync(id, ct));

    [HttpGet("{id:long}/events")]
    public async Task<ActionResult<List<SiteReportEventDto>>> Events(long id, CancellationToken ct)
        => Ok(await _reports.EventsAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<SiteReportDto>> Create(CreateSiteReportDto dto, CancellationToken ct)
    {
        var created = await _reports.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<SiteReportDto>> Update(long id, UpdateSiteReportDto dto, CancellationToken ct)
        => Ok(await _reports.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/submit")]
    public async Task<ActionResult<SiteReportDto>> Submit(long id, CancellationToken ct)
        => Ok(await _reports.SubmitAsync(id, ct));

    [HttpPost("{id:long}/review")]
    public async Task<ActionResult<SiteReportDto>> Review(long id, ReviewSiteReportDto dto, CancellationToken ct)
        => Ok(await _reports.ReviewAsync(id, dto, ct));

    [HttpPost("{id:long}/return")]
    public async Task<ActionResult<SiteReportDto>> Return(long id, ReturnSiteReportDto dto, CancellationToken ct)
        => Ok(await _reports.ReturnAsync(id, dto, ct));

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Discard(long id, CancellationToken ct)
    {
        await _reports.DiscardAsync(id, ct);
        return NoContent();
    }
}