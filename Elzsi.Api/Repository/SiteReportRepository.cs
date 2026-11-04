using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.SiteReports;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class SiteReportRepository : ISiteReportRepository
{
    private readonly AppDbContext _db;

    public SiteReportRepository(AppDbContext db) => _db = db;

    // A report belongs to a project, so the project scope decides what each user sees.
    private IQueryable<SiteReport> Scoped(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.SiteReports.Where(r => r.OrganizationId == scope.OrganizationId && ids.Contains(r.ProjectId));
    }

    private IQueryable<SiteReportDto> ToDtos(IQueryable<SiteReport> query) =>
        query.Select(r => new SiteReportDto
        {
            Id = r.Id,
            ProjectId = r.ProjectId,
            ProjectCode = r.Project.ProjectCode,
            ProjectName = r.Project.ProjectName,
            ProjectCompleted = r.Project.Status == ProjectStatus.Completed,
            ReportDate = r.ReportDate,
            WeatherCondition = r.WeatherCondition,
            WorkCompleted = r.WorkCompleted,
            WorkforceCount = r.WorkforceCount,
            Delays = r.Delays,
            SafetyIssues = r.SafetyIssues,
            NextDayPlan = r.NextDayPlan,
            Status = r.Status,
            CreatedById = r.CreatedBy,
            CreatedByName = _db.Users.Where(u => u.Id == r.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = r.CreatedAt,
            UpdatedAt = r.UpdatedAt,
            SubmittedAt = r.SubmittedAt,
            ReviewedByName = r.ReviewedBy == null ? null
                : _db.Users.Where(u => u.Id == r.ReviewedBy).Select(u => u.FullName).FirstOrDefault(),
            ReviewedAt = r.ReviewedAt,
            ReviewNote = r.ReviewNote,
            RowVersion = r.RowVersion
        });

    // ---------- reads ----------

    public async Task<PagedResult<SiteReportDto>> SearchAsync(DataScope scope, SiteReportListQuery q, CancellationToken ct)
    {
        var userId = scope.UserId;
        var query = Scoped(scope).AsNoTracking();

        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(r => r.ProjectId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(r => r.Status == s); }
        if (q.From.HasValue) { var f = q.From.Value; query = query.Where(r => r.ReportDate >= f); }
        if (q.To.HasValue) { var t = q.To.Value; query = query.Where(r => r.ReportDate <= t); }
        if (q.Mine == true) query = query.Where(r => r.CreatedBy == userId);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(r => r.WorkCompleted.Contains(s) || r.Project.ProjectCode.Contains(s) ||
                                     (r.Delays != null && r.Delays.Contains(s)));
        }

        IOrderedQueryable<SiteReport> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("date", false) => query.OrderBy(r => r.ReportDate),
            ("date", true) => query.OrderByDescending(r => r.ReportDate),
            ("project", false) => query.OrderBy(r => r.Project.ProjectCode),
            ("project", true) => query.OrderByDescending(r => r.Project.ProjectCode),
            ("status", false) => query.OrderBy(r => r.Status),
            ("status", true) => query.OrderByDescending(r => r.Status),
            ("workforce", false) => query.OrderBy(r => r.WorkforceCount),
            ("workforce", true) => query.OrderByDescending(r => r.WorkforceCount),
            ("created", false) => query.OrderBy(r => r.CreatedAt),
            ("created", true) => query.OrderByDescending(r => r.CreatedAt),
            _ => query.OrderByDescending(r => r.ReportDate)
        };

        return await ToDtos(ordered.ThenBy(r => r.Id)).ToPagedAsync(q, ct);
    }

    public Task<SiteReportDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct) =>
        ToDtos(Scoped(scope).AsNoTracking().Where(r => r.Id == id)).FirstOrDefaultAsync(ct);

    public Task<SiteReport?> GetEntityAsync(long id, DataScope scope, CancellationToken ct) =>
        Scoped(scope).FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<List<SiteReportEventDto>> EventsAsync(long reportId, CancellationToken ct) =>
        _db.SiteReportEvents.AsNoTracking()
            .Where(e => e.SiteReportId == reportId)
            .OrderBy(e => e.ActionAt).ThenBy(e => e.Id)
            .Select(e => new SiteReportEventDto
            {
                Id = e.Id,
                Action = e.Action,
                ActorName = _db.Users.Where(u => u.Id == e.ActorId).Select(u => u.FullName).FirstOrDefault(),
                ActionAt = e.ActionAt,
                Note = e.Note
            })
            .ToListAsync(ct);

    // ---------- checks and helpers ----------

    public Task<bool> ExistsAsync(long projectId, DateOnly date, long authorId, CancellationToken ct) =>
        _db.SiteReports.AnyAsync(r => r.ProjectId == projectId && r.ReportDate == date && r.CreatedBy == authorId, ct);

    public async Task<WorkforceSuggestionDto> WorkforceAsync(long orgId, long projectId, DateOnly date, CancellationToken ct)
    {
        var assigned = await _db.Workers.CountAsync(w =>
            w.OrganizationId == orgId && w.JoiningDate <= date &&
            w.Assignments.Any(a => a.ProjectId == projectId && a.FromDate <= date && (a.ToDate == null || a.ToDate >= date)), ct);

        var rows = await _db.AttendanceRecords.AsNoTracking()
            .Where(a => a.OrganizationId == orgId && a.ProjectId == projectId && a.AttendanceDate == date)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return new WorkforceSuggestionDto
        {
            ProjectId = projectId,
            Date = date,
            AssignedWorkers = assigned,
            MarkedWorkers = rows.Sum(r => r.Count),
            WorkersOnSite = rows
                .Where(r => r.Status == AttendanceStatus.Present || r.Status == AttendanceStatus.HalfDay || r.Status == AttendanceStatus.Overtime)
                .Sum(r => r.Count)
        };
    }

    // ---------- writes ----------

    public void Add(SiteReport report) => _db.SiteReports.Add(report);
    public void Remove(SiteReport report) => _db.SiteReports.Remove(report);
    public void AddEvent(SiteReportEvent evt) => _db.SiteReportEvents.Add(evt);

    public void SetOriginalRowVersion(SiteReport report, byte[] rowVersion) =>
        _db.Entry(report).Property(r => r.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}