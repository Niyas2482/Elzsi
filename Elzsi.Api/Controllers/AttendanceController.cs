using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Attendance;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// Every endpoint needs attendance.read to get in. The service then checks attendance.write
// or attendance.override for each action, and the user's project scope.
[ApiController]
[Route("api/attendance")]
[Authorize(Policy = Permissions.AttendanceRead)]
public class AttendanceController : ControllerBase
{
    private readonly IAttendanceService _attendance;

    public AttendanceController(IAttendanceService attendance) => _attendance = attendance;

    [HttpGet]
    public async Task<ActionResult<PagedResult<AttendanceDto>>> List([FromQuery] AttendanceListQuery q, CancellationToken ct)
        => Ok(await _attendance.ListAsync(q, ct));

    [HttpGet("day-sheet")]
    public async Task<ActionResult<DaySheetDto>> DaySheet([FromQuery] DaySheetQuery q, CancellationToken ct)
        => Ok(await _attendance.DaySheetAsync(q, ct));

    [HttpGet("summary")]
    public async Task<ActionResult<AttendanceSummaryDto>> Summary([FromQuery] AttendanceSummaryQuery q, CancellationToken ct)
        => Ok(await _attendance.SummaryAsync(q, ct));

    [HttpGet("summary/export")]
    public async Task<IActionResult> Export([FromQuery] AttendanceSummaryQuery q, CancellationToken ct)
    {
        var file = await _attendance.ExportSummaryAsync(q, ct);
        return File(file.Content, "text/csv; charset=utf-8", file.FileName);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<AttendanceDto>> Get(long id, CancellationToken ct)
        => Ok(await _attendance.GetAsync(id, ct));

    [HttpGet("{id:long}/corrections")]
    public async Task<ActionResult<List<CorrectionDto>>> Corrections(long id, CancellationToken ct)
        => Ok(await _attendance.CorrectionsAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<AttendanceDto>> Mark(MarkAttendanceDto dto, CancellationToken ct)
    {
        var created = await _attendance.MarkAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPost("bulk")]
    public async Task<ActionResult<BulkAttendanceResultDto>> Bulk(BulkMarkAttendanceDto dto, CancellationToken ct)
        => Created("/api/attendance", await _attendance.BulkMarkAsync(dto, ct));

    [HttpPut("{id:long}")]
    public async Task<ActionResult<AttendanceDto>> Correct(long id, CorrectAttendanceDto dto, CancellationToken ct)
        => Ok(await _attendance.CorrectAsync(id, dto, ct));
}