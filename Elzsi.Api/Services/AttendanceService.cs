using System.Text;
using System.Text.RegularExpressions;
using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Attendance;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

// Business rules only. Every database query is in AttendanceRepository.
public class AttendanceService : IAttendanceService
{
    private readonly IAttendanceRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;

    public AttendanceService(IAttendanceRepository repo, ICurrentUser user, IProjectAccessService access,
        IAuditService audit, IPermissionChecker perms)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
    }

    private sealed record Caps(bool Write, bool Override);

    private async Task<Caps> GetCapsAsync(CancellationToken ct) => new(
        await _perms.HasAsync(Permissions.AttendanceWrite, ct),
        await _perms.HasAsync(Permissions.AttendanceOverride, ct));

    // The projects this user may see. Passed to the repository on every read.
    private IQueryable<long> MyProjectIds() => _access.ScopedProjectIds();
    // ---------- read ----------

    public async Task<PagedResult<AttendanceDto>> ListAsync(AttendanceListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);       // 404 if this project is not yours

        var page = await _repo.SearchAsync(_user.OrganizationId, MyProjectIds(), q, ct);
        var caps = await GetCapsAsync(ct);
        var today = IndiaTime.Today;
        foreach (var a in page.Items) Decorate(a, caps, today);
        return page;
    }

    public async Task<AttendanceDto> GetAsync(long id, CancellationToken ct)
    {
        var dto = await _repo.GetDtoAsync(id, _user.OrganizationId, MyProjectIds(), ct)
                  ?? throw new NotFoundException("Attendance record not found.");
        Decorate(dto, await GetCapsAsync(ct), IndiaTime.Today);
        return dto;
    }

    public async Task<List<CorrectionDto>> CorrectionsAsync(long id, CancellationToken ct)
    {
        // The record must be one you may see before its history is shown.
        if (await _repo.GetDtoAsync(id, _user.OrganizationId, MyProjectIds(), ct) is null)
            throw new NotFoundException("Attendance record not found.");
        return await _repo.CorrectionsAsync(id, ct);
    }

    public async Task<DaySheetDto> DaySheetAsync(DaySheetQuery q, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(q.ProjectId, track: false, ct);   // 404 if not yours
        var caps = await GetCapsAsync(ct);
        var orgId = _user.OrganizationId;
        var today = IndiaTime.Today;

        string? reason = null;
        if (!caps.Write) reason = "You do not have permission to mark attendance.";
        else if (project.Status == ProjectStatus.Completed) reason = "This project is completed.";
        else if (q.Date > today) reason = "Attendance cannot be marked for a future date.";
        else if (!caps.Override && today.DayNumber - q.Date.DayNumber > AttendanceRules.WindowDays)
            reason = $"Attendance older than {AttendanceRules.WindowDays} days can only be entered by an admin.";

        var workers = await _repo.WorkersOnProjectAsync(orgId, q.ProjectId, q.Date, ct);
        var existing = (await _repo.ForDayAsync(orgId, q.ProjectId, q.Date, ct)).ToDictionary(a => a.WorkerId);
        var other = await _repo.HoursOnOtherProjectsAsync(orgId, workers.Select(w => w.Id).ToList(), q.Date, q.ProjectId, ct);

        var rows = new List<DaySheetRowDto>();
        foreach (var w in workers)
        {
            existing.TryGetValue(w.Id, out var record);
            if (record is not null) Decorate(record, caps, today);
            rows.Add(new DaySheetRowDto
            {
                WorkerId = w.Id,
                WorkerCode = w.Code,
                WorkerName = w.Name,
                Trade = w.Trade,
                OtherProjectHours = other.GetValueOrDefault(w.Id),
                Attendance = record
            });
        }

        // A record whose worker was moved off the project later must not disappear from the sheet.
        foreach (var rec in existing.Values.Where(r => workers.All(w => w.Id != r.WorkerId)))
        {
            Decorate(rec, caps, today);
            rows.Add(new DaySheetRowDto
            {
                WorkerId = rec.WorkerId,
                WorkerCode = rec.WorkerCode,
                WorkerName = rec.WorkerName,
                Trade = rec.TradeName,
                Attendance = rec
            });
        }

        return new DaySheetDto
        {
            ProjectId = project.Id,
            ProjectCode = project.ProjectCode,
            ProjectName = project.ProjectName,
            Date = q.Date,
            CanMark = reason is null,
            Reason = reason,
            Rows = rows.OrderBy(r => r.WorkerName).ToList()
        };
    }

    // ---------- mark one ----------

    public async Task<AttendanceDto> MarkAsync(MarkAttendanceDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();

        var orgId = _user.OrganizationId;
        var project = await _access.GetProjectAsync(dto.ProjectId, track: false, ct);   // 404 if not yours
        EnsureProjectOpen(project.Status);
        CheckDate(dto.AttendanceDate, caps.Override);

        var worker = await _repo.FindWorkerAsync(orgId, dto.ProjectId, dto.WorkerId, dto.AttendanceDate, ct)
                     ?? throw new BusinessRuleException("This worker is not assigned to this project on that date.");

        var problem = AttendanceRules.Validate(dto.Status, dto.HoursWorked, dto.OvertimeHours);
        if (problem is not null) throw new BusinessRuleException(problem);
        var (hours, overtime) = AttendanceRules.Normalize(dto.Status, dto.HoursWorked, dto.OvertimeHours);

        if (await _repo.ExistsAsync(dto.WorkerId, dto.ProjectId, dto.AttendanceDate, ct))
            throw new ConflictException($"Attendance for {worker.Name} on {dto.AttendanceDate:dd MMM yyyy} already exists. Use a correction to change it.");

        var other = (await _repo.HoursOnOtherProjectsAsync(orgId, new[] { dto.WorkerId }, dto.AttendanceDate, project.Id, ct))
            .GetValueOrDefault(dto.WorkerId);
        if (hours.HasValue && other + hours.Value > AttendanceRules.MaxHoursPerDay)
            throw new BusinessRuleException($"{worker.Name} already has {other} hours on other projects that day. A worker cannot pass 24 hours a day.");

        var record = NewRecord(orgId, project.Id, dto.WorkerId, dto.AttendanceDate, dto.Status, hours, overtime, dto.Remarks);
        _repo.Add(record);
        try
        {
            await _repo.SaveAsync(ct);                // the unique index is the final guard against a double entry
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException("Attendance for this worker and day already exists.");
        }

        _audit.Record("AttendanceMarked", "AttendanceRecord", record.Id, null, Snapshot(record));
        await _repo.SaveAsync(ct);

        return await GetAsync(record.Id, ct);
    }

    // ---------- mark many (all or nothing) ----------

    public async Task<BulkAttendanceResultDto> BulkMarkAsync(BulkMarkAttendanceDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();

        var orgId = _user.OrganizationId;
        var project = await _access.GetProjectAsync(dto.ProjectId, track: false, ct);   // 404 if not yours
        EnsureProjectOpen(project.Status);
        CheckDate(dto.AttendanceDate, caps.Override);

        var onProject = (await _repo.WorkersOnProjectAsync(orgId, dto.ProjectId, dto.AttendanceDate, ct)).ToDictionary(w => w.Id);
        var marked = await _repo.MarkedWorkerIdsAsync(dto.ProjectId, dto.AttendanceDate, ct);
        var other = await _repo.HoursOnOtherProjectsAsync(orgId, dto.Entries.Select(e => e.WorkerId).ToList(),
            dto.AttendanceDate, dto.ProjectId, ct);

        var errors = new Dictionary<string, List<string>>();
        void Fail(int index, string field, string message)
        {
            var key = $"Entries[{index}].{field}";
            if (!errors.TryGetValue(key, out var list)) errors[key] = list = new List<string>();
            list.Add(message);
        }

        var records = new List<AttendanceRecord>();
        for (var i = 0; i < dto.Entries.Count; i++)
        {
            var e = dto.Entries[i];

            if (!onProject.TryGetValue(e.WorkerId, out var worker))
            {
                Fail(i, "WorkerId", "This worker is not assigned to this project on that date.");
                continue;
            }
            if (marked.Contains(e.WorkerId))
            {
                Fail(i, "WorkerId", $"{worker.Name} is already marked for this day. Use a correction to change it.");
                continue;
            }

            var problem = AttendanceRules.Validate(e.Status, e.HoursWorked, e.OvertimeHours);
            if (problem is not null)
            {
                Fail(i, "HoursWorked", problem);
                continue;
            }

            var (hours, overtime) = AttendanceRules.Normalize(e.Status, e.HoursWorked, e.OvertimeHours);
            var elsewhere = other.GetValueOrDefault(e.WorkerId);
            if (hours.HasValue && elsewhere + hours.Value > AttendanceRules.MaxHoursPerDay)
            {
                Fail(i, "HoursWorked", $"{worker.Name} already has {elsewhere} hours on other projects that day (24 hours is the limit).");
                continue;
            }

            records.Add(NewRecord(orgId, dto.ProjectId, e.WorkerId, dto.AttendanceDate, e.Status, hours, overtime, e.Remarks));
        }

        if (errors.Count > 0)
            throw new RowErrorsException(errors.ToDictionary(k => k.Key, k => k.Value.ToArray()));

        _repo.AddRange(records);
        try
        {
            await _repo.SaveAsync(ct);                // one save, so either every row is stored or none
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException("Someone else just marked one of these workers. Reload the day sheet and try again.");
        }

        _audit.Record("AttendanceBulkMarked", "Project", project.Id, null,
            new { project.ProjectCode, Date = dto.AttendanceDate.ToString("yyyy-MM-dd"), Count = records.Count });
        await _repo.SaveAsync(ct);

        return new BulkAttendanceResultDto { Created = records.Count };
    }

    // ---------- correct (never overwrites silently) ----------

    public async Task<AttendanceDto> CorrectAsync(long id, CorrectAttendanceDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (string.IsNullOrWhiteSpace(dto.Reason) || dto.Reason.Trim().Length < 5)
            throw new BusinessRuleException("A reason of at least 5 characters is required.");
        var orgId = _user.OrganizationId;
        var record = await _repo.GetEntityAsync(id, orgId, MyProjectIds(), ct)
                     ?? throw new NotFoundException("Attendance record not found.");

        var project = await _access.GetProjectAsync(record.ProjectId, track: false, ct);
        EnsureProjectOpen(project.Status);

        if (!caps.Override && IndiaTime.Today.DayNumber - record.AttendanceDate.DayNumber > AttendanceRules.WindowDays)
            throw new ForbiddenException($"Attendance older than {AttendanceRules.WindowDays} days can only be corrected by an admin.");

        var problem = AttendanceRules.Validate(dto.Status, dto.HoursWorked, dto.OvertimeHours);
        if (problem is not null) throw new BusinessRuleException(problem);
        var (hours, overtime) = AttendanceRules.Normalize(dto.Status, dto.HoursWorked, dto.OvertimeHours);
        var remarks = dto.Remarks.ToNullIfBlank();

        if (record.Status == dto.Status && record.HoursWorked == hours &&
            record.OvertimeHours == overtime && record.Remarks == remarks)
            throw new BusinessRuleException("Nothing changed. Change at least one value.");

        if (hours.HasValue)
        {
            var other = (await _repo.HoursOnOtherProjectsAsync(orgId, new[] { record.WorkerId }, record.AttendanceDate, record.ProjectId, ct))
                .GetValueOrDefault(record.WorkerId);
            if (other + hours.Value > AttendanceRules.MaxHoursPerDay)
                throw new BusinessRuleException($"This worker already has {other} hours on other projects that day. A worker cannot pass 24 hours a day.");
        }

        var old = Snapshot(record);

        // If someone else saved first, the save fails with 409.
        _repo.SetOriginalRowVersion(record, dto.RowVersion);

        // The old values are kept forever in a correction row.
        _repo.AddCorrection(new AttendanceCorrection
        {
            OrganizationId = orgId,
            AttendanceId = record.Id,
            OldStatus = record.Status,
            NewStatus = dto.Status,
            OldHoursWorked = record.HoursWorked,
            NewHoursWorked = hours,
            OldOvertimeHours = record.OvertimeHours,
            NewOvertimeHours = overtime,
            OldRemarks = record.Remarks,
            NewRemarks = remarks,
            Reason = dto.Reason.Trim(),
            CorrectedBy = _user.UserId
        });

        record.Status = dto.Status;
        record.HoursWorked = hours;
        record.OvertimeHours = overtime;
        record.Remarks = remarks;
        record.UpdatedAt = DateTime.UtcNow;
        record.UpdatedBy = _user.UserId;

        _audit.Record("AttendanceCorrected", "AttendanceRecord", record.Id, old,
            new { New = Snapshot(record), Reason = dto.Reason.Trim() });
        await _repo.SaveAsync(ct);

        return await GetAsync(record.Id, ct);
    }

    // ---------- summary and export ----------

    public async Task<AttendanceSummaryDto> SummaryAsync(AttendanceSummaryQuery q, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(q.ProjectId, track: false, ct);   // 404 if not yours

        if (q.To < q.From) throw new BusinessRuleException("The to date cannot be earlier than the from date.");
        if (q.To.DayNumber - q.From.DayNumber + 1 > AttendanceRules.MaxSummaryDays)
            throw new BusinessRuleException($"The range can be {AttendanceRules.MaxSummaryDays} days at most.");

        var rows = await _repo.SummaryAsync(_user.OrganizationId, q.ProjectId, q.From, q.To, ct);

        return new AttendanceSummaryDto
        {
            ProjectId = project.Id,
            ProjectCode = project.ProjectCode,
            ProjectName = project.ProjectName,
            From = q.From,
            To = q.To,
            Rows = rows,
            Totals = new SummaryRowDto
            {
                PresentDays = rows.Sum(r => r.PresentDays),
                HalfDays = rows.Sum(r => r.HalfDays),
                OvertimeDays = rows.Sum(r => r.OvertimeDays),
                AbsentDays = rows.Sum(r => r.AbsentDays),
                LeaveDays = rows.Sum(r => r.LeaveDays),
                DaysMarked = rows.Sum(r => r.DaysMarked),
                WorkedDays = rows.Sum(r => r.WorkedDays),
                TotalHours = rows.Sum(r => r.TotalHours),
                OvertimeHours = rows.Sum(r => r.OvertimeHours)
            }
        };
    }

    public async Task<CsvFile> ExportSummaryAsync(AttendanceSummaryQuery q, CancellationToken ct)
    {
        var s = await SummaryAsync(q, ct);

        var sb = new StringBuilder();
        sb.AppendLine(CsvWriter.Row("Worker code", "Name", "Trade", "Present days", "Half days", "Overtime days",
            "Absent days", "Leave days", "Days marked", "Worked days", "Total hours", "Overtime hours"));
        foreach (var r in s.Rows)
            sb.AppendLine(CsvWriter.Row(r.WorkerCode, r.WorkerName, r.Trade, r.PresentDays, r.HalfDays, r.OvertimeDays,
                r.AbsentDays, r.LeaveDays, r.DaysMarked, r.WorkedDays, r.TotalHours, r.OvertimeHours));

        var safeCode = Regex.Replace(s.ProjectCode, "[^A-Za-z0-9_-]", "_");
        var bom = new UTF8Encoding(true).GetPreamble();                    // so Excel reads the text correctly
        return new CsvFile
        {
            Content = bom.Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray(),
            FileName = $"attendance-{safeCode}-{s.From:yyyy-MM-dd}-to-{s.To:yyyy-MM-dd}.csv"
        };
    }

    // ---------- private rules ----------

    private static void EnsureProjectOpen(ProjectStatus status)
    {
        if (status == ProjectStatus.Completed)
            throw new BusinessRuleException("The project is completed, so its attendance cannot be changed.");
    }

    private static void CheckDate(DateOnly date, bool canOverride)
    {
        var today = IndiaTime.Today;
        if (date > today)
            throw new BusinessRuleException("Attendance cannot be marked for a future date.");
        if (!canOverride && today.DayNumber - date.DayNumber > AttendanceRules.WindowDays)
            throw new ForbiddenException($"Attendance older than {AttendanceRules.WindowDays} days can only be entered by an admin.");
    }

    private AttendanceRecord NewRecord(long orgId, long projectId, long workerId, DateOnly date,
        AttendanceStatus status, decimal? hours, decimal overtime, string? remarks) => new()
        {
            OrganizationId = orgId,
            ProjectId = projectId,
            WorkerId = workerId,
            AttendanceDate = date,
            Status = status,
            HoursWorked = hours,
            OvertimeHours = overtime,
            Remarks = remarks.ToNullIfBlank(),
            CreatedBy = _user.UserId
        };

    private static void Decorate(AttendanceDto a, Caps caps, DateOnly today)
    {
        string? reason = null;
        if (!caps.Write) reason = "You do not have permission to correct attendance.";
        else if (a.ProjectCompleted) reason = "The project is completed.";
        else if (!caps.Override && today.DayNumber - a.AttendanceDate.DayNumber > AttendanceRules.WindowDays)
            reason = $"Attendance older than {AttendanceRules.WindowDays} days can only be corrected by an admin.";

        a.CanCorrect = reason is null;
        a.CorrectBlockedReason = reason;
    }

    private static object Snapshot(AttendanceRecord r) => new
    {
        r.WorkerId,
        r.ProjectId,
        Date = r.AttendanceDate.ToString("yyyy-MM-dd"),
        Status = r.Status.ToString(),
        r.HoursWorked,
        r.OvertimeHours,
        r.Remarks
    };
}