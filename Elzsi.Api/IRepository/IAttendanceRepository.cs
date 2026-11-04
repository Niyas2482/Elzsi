using Elzsi.Api.DTOs.Attendance;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

// Only database work lives here. Rules, scope decisions and audit belong to the service.
// Every read takes the allowed project ids, so a query cannot skip the scope check.
public interface IAttendanceRepository
{
    // ---- reads ----
    Task<PagedResult<AttendanceDto>> SearchAsync(long orgId, IQueryable<long> projectIds, AttendanceListQuery q, CancellationToken ct);
    Task<AttendanceDto?> GetDtoAsync(long id, long orgId, IQueryable<long> projectIds, CancellationToken ct);
    Task<AttendanceRecord?> GetEntityAsync(long id, long orgId, IQueryable<long> projectIds, CancellationToken ct);
    Task<List<AttendanceDto>> ForDayAsync(long orgId, long projectId, DateOnly date, CancellationToken ct);
    Task<List<CorrectionDto>> CorrectionsAsync(long attendanceId, CancellationToken ct);

    // ---- workers and hours ----
    Task<List<WorkerForDay>> WorkersOnProjectAsync(long orgId, long projectId, DateOnly date, CancellationToken ct);
    Task<WorkerForDay?> FindWorkerAsync(long orgId, long projectId, long workerId, DateOnly date, CancellationToken ct);
    Task<bool> ExistsAsync(long workerId, long projectId, DateOnly date, CancellationToken ct);
    Task<HashSet<long>> MarkedWorkerIdsAsync(long projectId, DateOnly date, CancellationToken ct);
    Task<Dictionary<long, decimal>> HoursOnOtherProjectsAsync(long orgId, IReadOnlyCollection<long> workerIds, DateOnly date, long excludeProjectId, CancellationToken ct);

    // ---- report ----
    Task<List<SummaryRowDto>> SummaryAsync(long orgId, long projectId, DateOnly fromDate, DateOnly toDate, CancellationToken ct);

    // ---- writes (saved together by SaveAsync) ----
    void Add(AttendanceRecord record);
    void AddRange(IEnumerable<AttendanceRecord> records);
    void AddCorrection(AttendanceCorrection correction);
    void SetOriginalRowVersion(AttendanceRecord record, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}