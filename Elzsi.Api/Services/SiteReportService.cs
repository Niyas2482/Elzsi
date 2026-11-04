using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.SiteReports;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

public class SiteReportService : ISiteReportService
{
    private readonly ISiteReportRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;

    public SiteReportService(ISiteReportRepository repo, ICurrentUser user, IProjectAccessService access,
        IAuditService audit, IPermissionChecker perms)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
    }

    private sealed record Caps(bool Write, bool Review);

    private async Task<Caps> GetCapsAsync(CancellationToken ct) => new(
        await _perms.HasAsync(Permissions.SiteReportsWrite, ct),
        await _perms.HasAsync(Permissions.SiteReportsReview, ct));

    private void Decorate(SiteReportDto r, Caps caps)
    {
        var editable = r.Status is SiteReportStatus.Draft or SiteReportStatus.Returned;

        r.IsMine = r.CreatedById == _user.UserId;
        r.CanEdit = caps.Write && r.IsMine && editable && !r.ProjectCompleted;
        r.CanSubmit = r.CanEdit;
        r.CanDiscard = caps.Write && r.IsMine && r.Status == SiteReportStatus.Draft;
        r.CanReview = caps.Review && r.Status == SiteReportStatus.Submitted && !r.ProjectCompleted;
    }

    // ---------- read ----------

    public async Task<PagedResult<SiteReportDto>> ListAsync(SiteReportListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);   // 404 if this project is not yours

        var page = await _repo.SearchAsync(_access.Scope(), q, ct);
        var caps = await GetCapsAsync(ct);
        foreach (var r in page.Items) Decorate(r, caps);
        return page;
    }

    public async Task<SiteReportDto> GetAsync(long id, CancellationToken ct)
    {
        var dto = await _repo.GetDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Site report not found.");
        Decorate(dto, await GetCapsAsync(ct));
        return dto;
    }

    public async Task<List<SiteReportEventDto>> EventsAsync(long id, CancellationToken ct)
    {
        await GetAsync(id, ct);                                   // 404 if you may not see it
        return await _repo.EventsAsync(id, ct);
    }

    public async Task<WorkforceSuggestionDto> WorkforceSuggestionAsync(WorkforceSuggestionQuery q, CancellationToken ct)
    {
        await _access.GetProjectAsync(q.ProjectId, track: false, ct);   // 404 if not yours
        return await _repo.WorkforceAsync(_user.OrganizationId, q.ProjectId, q.Date, ct);
    }

    // ---------- create / edit ----------

    public async Task<SiteReportDto> CreateAsync(CreateSiteReportDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();

        var project = await _access.GetProjectAsync(dto.ProjectId, track: false, ct);   // 404 if not allowed
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("Reports cannot be added to a completed project.");

        var today = IndiaTime.Today;
        if (dto.ReportDate > today)
            throw new BusinessRuleException("A report cannot be for a future date.");
        if (!caps.Review && today.DayNumber - dto.ReportDate.DayNumber > SiteReportRules.WindowDays)
            throw new ForbiddenException($"Reports older than {SiteReportRules.WindowDays} days can only be added by an admin.");

        if (await _repo.ExistsAsync(project.Id, dto.ReportDate, _user.UserId, ct))
            throw new ConflictException($"You already have a report for {project.ProjectCode} on {dto.ReportDate:dd MMM yyyy}. Open it and edit it.");

        var report = new SiteReport
        {
            OrganizationId = _user.OrganizationId,
            ProjectId = project.Id,
            ReportDate = dto.ReportDate,
            WeatherCondition = SiteReportRules.NormalizeWeather(dto.WeatherCondition),
            WorkCompleted = dto.WorkCompleted.Trim(),
            WorkforceCount = dto.WorkforceCount,
            Delays = dto.Delays.ToNullIfBlank(),
            SafetyIssues = dto.SafetyIssues.ToNullIfBlank(),
            NextDayPlan = dto.NextDayPlan.ToNullIfBlank(),
            Status = SiteReportStatus.Draft,
            CreatedBy = _user.UserId
        };

        _repo.Add(report);
        try
        {
            await _repo.SaveAsync(ct);               // the unique index is the final guard against a double report
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException("You already have a report for this project and day.");
        }

        _audit.Record("SiteReportCreated", "SiteReport", report.Id, null, Snapshot(report));
        await _repo.SaveAsync(ct);

        return await GetAsync(report.Id, ct);
    }

    public async Task<SiteReportDto> UpdateAsync(long id, UpdateSiteReportDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();

        var report = await LoadOwnEditableAsync(id, ct);
        var old = Snapshot(report);

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(report, dto.RowVersion);

        report.WeatherCondition = SiteReportRules.NormalizeWeather(dto.WeatherCondition);
        report.WorkCompleted = dto.WorkCompleted.Trim();
        report.WorkforceCount = dto.WorkforceCount;
        report.Delays = dto.Delays.ToNullIfBlank();
        report.SafetyIssues = dto.SafetyIssues.ToNullIfBlank();
        report.NextDayPlan = dto.NextDayPlan.ToNullIfBlank();
        report.UpdatedAt = DateTime.UtcNow;
        report.UpdatedBy = _user.UserId;

        _audit.Record("SiteReportUpdated", "SiteReport", id, old, Snapshot(report));
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    // ---------- the review cycle ----------

    public async Task<SiteReportDto> SubmitAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();

        var report = await LoadOwnEditableAsync(id, ct);
        var now = DateTime.UtcNow;

        report.Status = SiteReportStatus.Submitted;
        report.SubmittedAt = now;
        report.ReviewedBy = null;                     // the old review is kept in the timeline
        report.ReviewedAt = null;
        report.ReviewNote = null;
        report.UpdatedAt = now;
        report.UpdatedBy = _user.UserId;

        _repo.AddEvent(new SiteReportEvent
        {
            OrganizationId = report.OrganizationId,
            SiteReportId = id,
            Action = SiteReportAction.Submitted,
            ActorId = _user.UserId,
            ActionAt = now
        });
        _audit.Record("SiteReportSubmitted", "SiteReport", id);
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task<SiteReportDto> ReviewAsync(long id, ReviewSiteReportDto dto, CancellationToken ct)
    {
        var report = await LoadSubmittedForReviewAsync(id, ct);
        var now = DateTime.UtcNow;
        var note = dto.Note.ToNullIfBlank();

        report.Status = SiteReportStatus.Reviewed;
        report.ReviewedBy = _user.UserId;
        report.ReviewedAt = now;
        report.ReviewNote = note;
        report.UpdatedAt = now;
        report.UpdatedBy = _user.UserId;

        _repo.AddEvent(new SiteReportEvent
        {
            OrganizationId = report.OrganizationId,
            SiteReportId = id,
            Action = SiteReportAction.Reviewed,
            ActorId = _user.UserId,
            ActionAt = now,
            Note = note
        });
        _audit.Record("SiteReportReviewed", "SiteReport", id, null, new { Note = note });
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task<SiteReportDto> ReturnAsync(long id, ReturnSiteReportDto dto, CancellationToken ct)
    {
        var report = await LoadSubmittedForReviewAsync(id, ct);
        var now = DateTime.UtcNow;
        var note = dto.Note.Trim();

        report.Status = SiteReportStatus.Returned;
        report.ReviewedBy = _user.UserId;
        report.ReviewedAt = now;
        report.ReviewNote = note;
        report.UpdatedAt = now;
        report.UpdatedBy = _user.UserId;

        _repo.AddEvent(new SiteReportEvent
        {
            OrganizationId = report.OrganizationId,
            SiteReportId = id,
            Action = SiteReportAction.Returned,
            ActorId = _user.UserId,
            ActionAt = now,
            Note = note
        });
        _audit.Record("SiteReportReturned", "SiteReport", id, null, new { Note = note });
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task DiscardAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();

        var report = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Site report not found.");
        if (report.CreatedBy != _user.UserId) throw new ForbiddenException("Only the author can discard this report.");
        if (report.Status != SiteReportStatus.Draft)
            throw new BusinessRuleException("Only a draft can be discarded. A submitted report is kept for the record.");

        _audit.Record("SiteReportDiscarded", "SiteReport", id, Snapshot(report));
        _repo.Remove(report);                          // a draft has no history yet, so it is safe to remove
        await _repo.SaveAsync(ct);
    }

    // ---------- private rules ----------

    // The report must be yours, still open for editing (Draft or Returned), and its project not completed.
    private async Task<SiteReport> LoadOwnEditableAsync(long id, CancellationToken ct)
    {
        var report = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Site report not found.");

        if (report.CreatedBy != _user.UserId)
            throw new ForbiddenException("Only the author can change this report.");
        if (report.Status is not (SiteReportStatus.Draft or SiteReportStatus.Returned))
            throw new BusinessRuleException($"A {report.Status} report cannot be changed.");

        var project = await _access.GetProjectAsync(report.ProjectId, track: false, ct);
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("The project is completed, so its reports cannot be changed.");

        return report;
    }

    private async Task<SiteReport> LoadSubmittedForReviewAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Review) throw new ForbiddenException("Only a reviewer can do this.");

        var report = await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Site report not found.");
        if (report.Status != SiteReportStatus.Submitted)
            throw new BusinessRuleException($"Only a submitted report can be reviewed. This one is {report.Status}.");

        return report;
    }

    private static object Snapshot(SiteReport r) => new
    {
        r.ProjectId,
        Date = r.ReportDate.ToString("yyyy-MM-dd"),
        r.WeatherCondition,
        r.WorkCompleted,
        r.WorkforceCount,
        r.Delays,
        r.SafetyIssues,
        r.NextDayPlan,
        Status = r.Status.ToString()
    };
}