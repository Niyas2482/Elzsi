using Elzsi.Api.DTOs.Attendance;
using Elzsi.Api.DTOs.Common;

namespace Elzsi.Api.IServices;

public interface IAttendanceService
{
    Task<PagedResult<AttendanceDto>> ListAsync(AttendanceListQuery q, CancellationToken ct);
    Task<AttendanceDto> GetAsync(long id, CancellationToken ct);
    Task<List<CorrectionDto>> CorrectionsAsync(long id, CancellationToken ct);
    Task<DaySheetDto> DaySheetAsync(DaySheetQuery q, CancellationToken ct);
    Task<AttendanceDto> MarkAsync(MarkAttendanceDto dto, CancellationToken ct);
    Task<BulkAttendanceResultDto> BulkMarkAsync(BulkMarkAttendanceDto dto, CancellationToken ct);
    Task<AttendanceDto> CorrectAsync(long id, CorrectAttendanceDto dto, CancellationToken ct);
    Task<AttendanceSummaryDto> SummaryAsync(AttendanceSummaryQuery q, CancellationToken ct);
    Task<CsvFile> ExportSummaryAsync(AttendanceSummaryQuery q, CancellationToken ct);
}