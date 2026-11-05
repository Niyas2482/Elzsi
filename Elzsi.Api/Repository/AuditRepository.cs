using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class AuditRepository : IAuditRepository
{
    private readonly AppDbContext _db;
    public AuditRepository(AppDbContext db) => _db = db;

    public void Add(AuditLog log) => _db.AuditLogs.Add(log);

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);

    public async Task<PagedResult<AuditLogDto>> SearchAsync(
        long orgId, AuditLogQuery q, CancellationToken ct)
    {
        var query = _db.AuditLogs.AsNoTracking()
                       .Where(a => a.OrganizationId == orgId);

        if (!string.IsNullOrWhiteSpace(q.EntityType))
        { var et = q.EntityType; query = query.Where(a => a.EntityType == et); }

        if (q.EntityId.HasValue)
        { var id = q.EntityId.Value.ToString(); query = query.Where(a => a.EntityId == id); }

        if (q.UserId.HasValue)
        { var id = q.UserId.Value; query = query.Where(a => a.UserId == id); }

        if (!string.IsNullOrWhiteSpace(q.Action))
        { var ac = q.Action; query = query.Where(a => a.Action.Contains(ac)); }

        if (q.From.HasValue)
        { var f = q.From.Value.ToDateTime(TimeOnly.MinValue); query = query.Where(a => a.OccurredAt >= f); }

        if (q.To.HasValue)
        { var t = q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue); query = query.Where(a => a.OccurredAt < t); }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(a => a.Action.Contains(s) || a.EntityType.Contains(s));
        }

        // Count for paging
        var totalCount = await query.CountAsync(ct);

        var pageSize = q.PageSize > 0 ? q.PageSize : 25;
        var page = q.Page > 0 ? q.Page : 1;

        // Fetch the page with user name joined in SQL
        var rows = await query
            .OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new
            {
                a.Id,
                a.Action,
                a.EntityType,
                a.EntityId,
                a.UserId,
                a.OldValues,
                a.NewValues,
                a.OccurredAt,
                UserName = a.UserId == null ? null
                    : _db.Users.Where(u => u.Id == a.UserId)
                               .Select(u => u.FullName).FirstOrDefault()
            })
            .ToListAsync(ct);

        // TryParse is done in memory, not in the expression tree
        var items = rows.Select(a => new AuditLogDto
        {
            Id = a.Id,
            Action = a.Action,
            EntityType = a.EntityType,
            EntityId = a.EntityId != null && long.TryParse(a.EntityId, out var eid) ? eid : null,
            UserId = a.UserId,
            UserName = a.UserName,
            OldValues = a.OldValues,
            NewValues = a.NewValues,
            CreatedAt = a.OccurredAt,
        }).ToList();

        return new PagedResult<AuditLogDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
        };
    }
}