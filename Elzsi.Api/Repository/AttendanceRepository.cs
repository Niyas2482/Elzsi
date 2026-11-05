using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Attendance;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class AttendanceRepository : IAttendanceRepository
{
    private readonly AppDbContext _db;

    public AttendanceRepository(AppDbContext db) => _db = db;

    // The scope (company and allowed projects) is a required part of every read.
    private IQueryable<AttendanceRecord> Scoped(long orgId, IQueryable<long> projectIds) =>
        _db.AttendanceRecords.Where(a => a.OrganizationId == orgId && projectIds.Contains(a.ProjectId));

    private IQueryable<AttendanceDto> ToDtos(IQueryable<AttendanceRecord> query) =>
        query.Select(a => new AttendanceDto
        {
            Id = a.Id,
            WorkerId = a.WorkerId,
            WorkerCode = a.Worker.WorkerCode,
            WorkerName = a.Worker.FullName,
            TradeName = a.Worker.Trade.Name,
            ProjectId = a.ProjectId,
            ProjectCode = a.Project.ProjectCode,
            ProjectName = a.Project.ProjectName,
            ProjectCompleted = a.Project.Status == ProjectStatus.Completed,
            AttendanceDate = a.AttendanceDate,
            Status = a.Status,
            HoursWorked = a.HoursWorked,
            OvertimeHours = a.OvertimeHours,
            Remarks = a.Remarks,
            MarkedByName = _db.Users.Where(u => u.Id == a.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = a.CreatedAt,
            UpdatedAt = a.UpdatedAt,
            CorrectionCount = a.Corrections.Count,
            RowVersion = a.RowVersion
        });

    // ---------- reads ----------

    public async Task<PagedResult<AttendanceDto>> SearchAsync(long orgId, IQueryable<long> projectIds, AttendanceListQuery q, CancellationToken ct)
    {
        var query = Scoped(orgId, projectIds).AsNoTracking();

        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(a => a.ProjectId == id); }
        if (q.WorkerId.HasValue) { var id = q.WorkerId.Value; query = query.Where(a => a.WorkerId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(a => a.Status == s); }
        if (q.From.HasValue) { var f = q.From.Value; query = query.Where(a => a.AttendanceDate >= f); }
        if (q.To.HasValue) { var t = q.To.Value; query = query.Where(a => a.AttendanceDate <= t); }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(a => a.Worker.FullName.Contains(s) || a.Worker.WorkerCode.Contains(s));
        }

        IOrderedQueryable<AttendanceRecord> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("date", false) => query.OrderBy(a => a.AttendanceDate),
            ("date", true) => query.OrderByDescending(a => a.AttendanceDate),
            ("worker", false) => query.OrderBy(a => a.Worker.FullName),
            ("worker", true) => query.OrderByDescending(a => a.Worker.FullName),
            ("project", false) => query.OrderBy(a => a.Project.ProjectCode),
            ("project", true) => query.OrderByDescending(a => a.Project.ProjectCode),
            ("status", false) => query.OrderBy(a => a.Status),
            ("status", true) => query.OrderByDescending(a => a.Status),
            ("hours", false) => query.OrderBy(a => a.HoursWorked),
            ("hours", true) => query.OrderByDescending(a => a.HoursWorked),
            ("created", false) => query.OrderBy(a => a.CreatedAt),
            ("created", true) => query.OrderByDescending(a => a.CreatedAt),
            _ => query.OrderByDescending(a => a.AttendanceDate)
        };

        return await ToDtos(ordered.ThenBy(a => a.Worker.FullName).ThenBy(a => a.Id)).ToPagedAsync(q, ct);
    }

    public Task<AttendanceDto?> GetDtoAsync(long id, long orgId, IQueryable<long> projectIds, CancellationToken ct) =>
        ToDtos(Scoped(orgId, projectIds).AsNoTracking().Where(a => a.Id == id)).FirstOrDefaultAsync(ct);

    public Task<AttendanceRecord?> GetEntityAsync(long id, long orgId, IQueryable<long> projectIds, CancellationToken ct) =>
        Scoped(orgId, projectIds).FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<List<AttendanceDto>> ForDayAsync(long orgId, long projectId, DateOnly date, CancellationToken ct) =>
        ToDtos(_db.AttendanceRecords.AsNoTracking()
                .Where(a => a.OrganizationId == orgId && a.ProjectId == projectId && a.AttendanceDate == date))
            .ToListAsync(ct);

    public Task<List<CorrectionDto>> CorrectionsAsync(long attendanceId, CancellationToken ct) =>
        _db.AttendanceCorrections.AsNoTracking()
            .Where(c => c.AttendanceId == attendanceId)
            .OrderByDescending(c => c.CorrectedAt).ThenByDescending(c => c.Id)
            .Select(c => new CorrectionDto
            {
                Id = c.Id,
                OldStatus = c.OldStatus,
                NewStatus = c.NewStatus,
                OldHoursWorked = c.OldHoursWorked,
                NewHoursWorked = c.NewHoursWorked,
                OldOvertimeHours = c.OldOvertimeHours,
                NewOvertimeHours = c.NewOvertimeHours,
                OldRemarks = c.OldRemarks,
                NewRemarks = c.NewRemarks,
                Reason = c.Reason,
                CorrectedByName = _db.Users.Where(u => u.Id == c.CorrectedBy).Select(u => u.FullName).FirstOrDefault(),
                CorrectedAt = c.CorrectedAt
            })
            .ToListAsync(ct);

    // ---------- workers and hours ----------

    // A worker "is on the project that day" when an assignment covers that date.
    private IQueryable<Worker> OnProject(long orgId, long projectId, DateOnly date) =>
        _db.Workers.AsNoTracking().Where(w =>
            w.OrganizationId == orgId && w.JoiningDate <= date &&
            w.Assignments.Any(a => a.ProjectId == projectId && a.FromDate <= date && (a.ToDate == null || a.ToDate >= date)));

    public Task<List<WorkerForDay>> WorkersOnProjectAsync(long orgId, long projectId, DateOnly date, CancellationToken ct) =>
        OnProject(orgId, projectId, date)
            .OrderBy(w => w.FullName)
            .Select(w => new WorkerForDay { Id = w.Id, Code = w.WorkerCode, Name = w.FullName, Trade = w.Trade.Name, Status = w.Status })
            .ToListAsync(ct);

    public Task<WorkerForDay?> FindWorkerAsync(long orgId, long projectId, long workerId, DateOnly date, CancellationToken ct) =>
        OnProject(orgId, projectId, date)
            .Where(w => w.Id == workerId)
            .Select(w => new WorkerForDay { Id = w.Id, Code = w.WorkerCode, Name = w.FullName, Trade = w.Trade.Name, Status = w.Status })
            .FirstOrDefaultAsync(ct);

    public Task<bool> ExistsAsync(long workerId, long projectId, DateOnly date, CancellationToken ct) =>
        _db.AttendanceRecords.AnyAsync(a => a.WorkerId == workerId && a.ProjectId == projectId && a.AttendanceDate == date, ct);

    public async Task<HashSet<long>> MarkedWorkerIdsAsync(long projectId, DateOnly date, CancellationToken ct) =>
        (await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.ProjectId == projectId && a.AttendanceDate == date)
            .Select(a => a.WorkerId)
            .ToListAsync(ct)).ToHashSet();

    public async Task<Dictionary<long, decimal>> HoursOnOtherProjectsAsync(
        long orgId, IReadOnlyCollection<long> workerIds, DateOnly date, long excludeProjectId, CancellationToken ct)
    {
        var ids = workerIds.ToList();
        var rows = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.OrganizationId == orgId && a.AttendanceDate == date &&
                        a.ProjectId != excludeProjectId && ids.Contains(a.WorkerId))
            .GroupBy(a => a.WorkerId)
            .Select(g => new { WorkerId = g.Key, Hours = g.Sum(x => x.HoursWorked ?? 0m) })
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.WorkerId, r => r.Hours);
    }

    // ---------- report ----------

    public async Task<List<SummaryRowDto>> SummaryAsync(long orgId, long projectId, DateOnly fromDate, DateOnly toDate, CancellationToken ct)
    {
        var agg = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.OrganizationId == orgId && a.ProjectId == projectId &&
                        a.AttendanceDate >= fromDate && a.AttendanceDate <= toDate)
            .GroupBy(a => new { a.WorkerId, a.Status })
            .Select(g => new
            {
                g.Key.WorkerId,
                g.Key.Status,
                Days = g.Count(),
                Hours = g.Sum(x => x.HoursWorked ?? 0m),
                Overtime = g.Sum(x => x.OvertimeHours)
            })
            .ToListAsync(ct);

        var markedIds = agg.Select(x => x.WorkerId).Distinct().ToList();

        // Everyone who was on the project during the range, plus anyone who has a record in it.
        var workers = await _db.Workers.AsNoTracking()
            .Where(w => w.OrganizationId == orgId &&
                        (markedIds.Contains(w.Id) ||
                         w.Assignments.Any(a => a.ProjectId == projectId && a.FromDate <= toDate &&
                                                (a.ToDate == null || a.ToDate >= fromDate))))
            .OrderBy(w => w.FullName)
            .Select(w => new { w.Id, w.WorkerCode, w.FullName, Trade = w.Trade.Name })
            .ToListAsync(ct);

        var rows = new List<SummaryRowDto>();
        foreach (var w in workers)
        {
            var mine = agg.Where(x => x.WorkerId == w.Id).ToList();
            int DaysOf(AttendanceStatus s) => mine.Where(x => x.Status == s).Select(x => x.Days).FirstOrDefault();

            var present = DaysOf(AttendanceStatus.Present);
            var half = DaysOf(AttendanceStatus.HalfDay);
            var overtimeDays = DaysOf(AttendanceStatus.Overtime);

            rows.Add(new SummaryRowDto
            {
                WorkerId = w.Id,
                WorkerCode = w.WorkerCode,
                WorkerName = w.FullName,
                Trade = w.Trade,
                PresentDays = present,
                HalfDays = half,
                OvertimeDays = overtimeDays,
                AbsentDays = DaysOf(AttendanceStatus.Absent),
                LeaveDays = DaysOf(AttendanceStatus.Leave),
                DaysMarked = mine.Sum(x => x.Days),
                WorkedDays = AttendanceRules.WorkedDays(present, half, overtimeDays),
                TotalHours = mine.Sum(x => x.Hours),
                OvertimeHours = mine.Sum(x => x.Overtime)
            });
        }
        return rows;
    }

    // ---------- writes ----------

    public void Add(AttendanceRecord record) => _db.AttendanceRecords.Add(record);
    public void AddRange(IEnumerable<AttendanceRecord> records) => _db.AttendanceRecords.AddRange(records);
    public void AddCorrection(AttendanceCorrection correction) => _db.AttendanceCorrections.Add(correction);

    public void SetOriginalRowVersion(AttendanceRecord record, byte[] rowVersion) =>
        _db.Entry(record).Property(r => r.RowVersion).OriginalValue = rowVersion;

    // The audit rows the service adds live in the same DbContext, so this saves them together.
    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}