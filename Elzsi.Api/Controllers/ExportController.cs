
using System.Globalization;
using System.Text;
using Elzsi.Api.Constants;
using Elzsi.Api.Data;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/export")]
[Authorize]
public class ExportController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _user;

    public ExportController(AppDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    private static string Csv(params object?[] cols) =>
        string.Join(',', cols.Select(c =>
        {
            var s = c?.ToString() ?? "";

            return s.Contains(',') || s.Contains('"') ||
                   s.Contains('\n') || s.Contains('\r')
                ? $"\"{s.Replace("\"", "\"\"")}\""
                : s;
        }));

    private FileContentResult CsvFile(StringBuilder sb, string name) =>
        File(
            Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray(),
            "text/csv; charset=utf-8",
            $"{name}-{DateTime.UtcNow:yyyyMMdd}.csv");


    // =====================================================
    // 1. ATTENDANCE EXPORT
    // GET /api/export/attendance
    // =====================================================

    [HttpGet("attendance")]
    [Authorize(Policy = Permissions.AttendanceRead)]
    public async Task<IActionResult> Attendance(
        [FromQuery] long projectId,
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken ct)
    {
        if (year < 1 || year > 9999 || month < 1 || month > 12)
            return BadRequest("Invalid year or month.");

        var orgId = _user.OrganizationId;

        var from = new DateOnly(year, month, 1);
        var to = from.AddMonths(1);

        var rows = await _db.AttendanceRecords
            .AsNoTracking()
            .Where(a =>
                a.ProjectId == projectId &&
                a.OrganizationId == orgId &&
                a.AttendanceDate >= from &&
                a.AttendanceDate < to)
            .OrderBy(a => a.AttendanceDate)
            .ThenBy(a => a.Worker.FullName)
            .Select(a => new
            {
                Date = a.AttendanceDate,
                WorkerName = a.Worker.FullName,
                WorkerCode = a.Worker.WorkerCode,
                Trade = a.Worker.Trade.Name,
                a.Status,
                a.HoursWorked,
                a.OvertimeHours
            })
            .ToListAsync(ct);

        var sb = new StringBuilder();

        sb.AppendLine(Csv(
            "Date",
            "Worker Code",
            "Worker Name",
            "Trade",
            "Status",
            "Hours Worked",
            "Overtime Hours"));

        foreach (var r in rows)
        {
            sb.AppendLine(Csv(
                r.Date.ToString("yyyy-MM-dd"),
                r.WorkerCode,
                r.WorkerName,
                r.Trade,
                r.Status.ToString(),
                r.HoursWorked?.ToString("F1", CultureInfo.InvariantCulture) ?? "",
                r.OvertimeHours.ToString("F1", CultureInfo.InvariantCulture)));
        }

        return CsvFile(sb, $"attendance-{year}-{month:D2}");
    }


    // =====================================================
    // 2. EXPENSES EXPORT
    // GET /api/export/expenses
    // =====================================================

    [HttpGet("expenses")]
    [Authorize(Policy = Permissions.FinanceRead)]
    public async Task<IActionResult> Expenses(
        [FromQuery] long? projectId,
        [FromQuery] string? from,
        [FromQuery] string? to,
        CancellationToken ct)
    {
        var orgId = _user.OrganizationId;

        var query = _db.Expenses
            .AsNoTracking()
            .Where(e => e.OrganizationId == orgId);

        if (projectId.HasValue)
        {
            var id = projectId.Value;
            query = query.Where(e => e.ProjectId == id);
        }

        if (DateOnly.TryParse(from, out var f))
            query = query.Where(e => e.ExpenseDate >= f);

        if (DateOnly.TryParse(to, out var t))
            query = query.Where(e => e.ExpenseDate <= t);

        var rows = await query
            .OrderBy(e => e.ExpenseDate)
            .ThenBy(e => e.ExpenseNumber)
            .Select(e => new
            {
                e.ExpenseNumber,
                ProjectCode = e.Project.ProjectCode,
                Category = e.Category.Name,
                e.ExpenseDate,
                e.Amount,
                e.Description,
                Vendor = e.Vendor ?? "",
                e.Status,
                CreatedBy = _db.Users
                    .Where(u => u.Id == e.CreatedBy)
                    .Select(u => u.FullName)
                    .FirstOrDefault() ?? ""
            })
            .ToListAsync(ct);

        var sb = new StringBuilder();

        sb.AppendLine(Csv(
            "Number",
            "Project",
            "Category",
            "Date",
            "Amount",
            "Description",
            "Vendor",
            "Status",
            "Created By"));

        foreach (var r in rows)
        {
            sb.AppendLine(Csv(
                r.ExpenseNumber,
                r.ProjectCode,
                r.Category,
                r.ExpenseDate.ToString("yyyy-MM-dd"),
                r.Amount.ToString("F2", CultureInfo.InvariantCulture),
                r.Description,
                r.Vendor,
                r.Status.ToString(),
                r.CreatedBy));
        }

        return CsvFile(sb, "expenses");
    }


    // =====================================================
    // 3. STOCK MOVEMENTS EXPORT
    // GET /api/export/stock
    // =====================================================

    [HttpGet("stock")]
    [Authorize(Policy = Permissions.InventoryRead)]
    public async Task<IActionResult> Stock(
        [FromQuery] long? locationId,
        [FromQuery] string? from,
        [FromQuery] string? to,
        CancellationToken ct)
    {
        var orgId = _user.OrganizationId;

        var query = _db.StockMovements
            .AsNoTracking()
            .Where(s => s.OrganizationId == orgId);

        if (locationId.HasValue)
        {
            var id = locationId.Value;

            query = query.Where(s =>
                s.DestinationLocationId == id ||
                s.SourceLocationId == id);
        }

        if (DateOnly.TryParse(from, out var f))
            query = query.Where(s => s.TransactionDate >= f);

        if (DateOnly.TryParse(to, out var t))
            query = query.Where(s => s.TransactionDate <= t);

        var rows = await query
            .OrderBy(s => s.TransactionDate)
            .ThenBy(s => s.Id)
            .Select(s => new
            {
                s.TransactionDate,
                Location = s.DestinationLocationId != null
                    ? s.DestinationLocation!.Name
                    : s.SourceLocation!.Name,
                MaterialCode = s.Material.MaterialCode,
                MaterialName = s.Material.Name,
                Unit = s.Material.Unit.Code,
                s.MovementType,
                s.Quantity,
                s.UnitCost,
                Notes = s.Reason ?? s.Reference ?? ""
            })
            .ToListAsync(ct);

        var sb = new StringBuilder();

        sb.AppendLine(Csv(
            "Date",
            "Location",
            "Material Code",
            "Material Name",
            "Unit",
            "Movement Type",
            "Quantity",
            "Unit Cost",
            "Notes"));

        foreach (var r in rows)
        {
            sb.AppendLine(Csv(
                r.TransactionDate.ToString("yyyy-MM-dd"),
                r.Location,
                r.MaterialCode,
                r.MaterialName,
                r.Unit,
                r.MovementType.ToString(),
                r.Quantity.ToString("F3", CultureInfo.InvariantCulture),
                r.UnitCost?.ToString("F4", CultureInfo.InvariantCulture) ?? "",
                r.Notes));
        }

        return CsvFile(sb, "stock-movements");
    }


    // =====================================================
    // 4. PETTY CASH EXPORT
    // GET /api/export/petty-cash
    // =====================================================

    [HttpGet("petty-cash")]
    [Authorize(Policy = Permissions.PettyCashRead)]
    public async Task<IActionResult> PettyCash(
        [FromQuery] long accountId,
        CancellationToken ct)
    {
        var orgId = _user.OrganizationId;

        var rows = await _db.PettyCashTransactions
            .AsNoTracking()
            .Where(t =>
                t.AccountId == accountId &&
                t.Account.OrganizationId == orgId)
            .OrderBy(t => t.TransactionDate)
            .ThenBy(t => t.Id)
            .Select(t => new
            {
                t.TransactionDate,
                t.TxNumber,
                t.TxType,
                t.Amount,
                t.BalanceAfter,
                t.Description,
                t.ReferenceNumber,
                t.VoucherNumber,
                t.ReplenishStatus,
                CreatedBy = _db.Users
                    .Where(u => u.Id == t.CreatedBy)
                    .Select(u => u.FullName)
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        var sb = new StringBuilder();

        sb.AppendLine(Csv(
            "Date",
            "Tx Number",
            "Type",
            "Amount",
            "Balance After",
            "Description",
            "Reference",
            "Voucher",
            "Replenish Status",
            "Recorded By"));

        foreach (var r in rows)
        {
            sb.AppendLine(Csv(
                r.TransactionDate.ToString("yyyy-MM-dd"),
                r.TxNumber,
                r.TxType.ToString(),
                r.Amount.ToString("F2", CultureInfo.InvariantCulture),
                r.BalanceAfter.ToString("F2", CultureInfo.InvariantCulture),
                r.Description,
                r.ReferenceNumber ?? "",
                r.VoucherNumber ?? "",
                r.ReplenishStatus?.ToString() ?? "",
                r.CreatedBy ?? ""));
        }

        return CsvFile(sb, $"petty-cash-{accountId}");
    }
}
