using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Notifications;
using Elzsi.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

public interface INotificationService
{
    // Called by other services to fire a notification
    void Notify(long userId, NotificationType type, string title, string message, string? linkUrl = null, string? linkLabel = null);

    // Called by the API controller
    Task<NotificationListDto> GetForUserAsync(long userId, long orgId, int page, CancellationToken ct);
    Task<int> UnreadCountAsync(long userId, CancellationToken ct);
    Task MarkReadAsync(long userId, long? notificationId, CancellationToken ct); // null = mark all
    Task DeleteAsync(long userId, long notificationId, CancellationToken ct);
}

public class NotificationService : INotificationService
{
    private readonly AppDbContext _db;

    public NotificationService(AppDbContext db) => _db = db;

    public void Notify(long userId, NotificationType type, string title, string message, string? linkUrl = null, string? linkLabel = null)
    {
        // This is called synchronously — EF tracks the entity and it will be saved when the caller calls SaveAsync.
        _db.Notifications.Add(new Notification
        {
            OrganizationId = _db.Users.Where(u => u.Id == userId).Select(u => u.OrganizationId).FirstOrDefault(),
            UserId = userId,
            Type = type,
            Title = title,
            Message = message,
            LinkUrl = linkUrl,
            LinkLabel = linkLabel,
        });
    }

    public async Task<NotificationListDto> GetForUserAsync(long userId, long orgId, int page, CancellationToken ct)
    {
        const int pageSize = 20;
        var query = _db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && n.OrganizationId == orgId)
            .OrderByDescending(n => n.CreatedAt);

        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                Type = n.Type.ToString(),
                Title = n.Title,
                Message = n.Message,
                LinkUrl = n.LinkUrl,
                LinkLabel = n.LinkLabel,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt,
            }).ToListAsync(ct);

        return new NotificationListDto
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
            UnreadCount = await UnreadCountAsync(userId, ct),
        };
    }

    public Task<int> UnreadCountAsync(long userId, CancellationToken ct) =>
        _db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);

    public async Task MarkReadAsync(long userId, long? notificationId, CancellationToken ct)
    {
        if (notificationId.HasValue)
        {
            var n = await _db.Notifications.FirstOrDefaultAsync(x => x.Id == notificationId && x.UserId == userId, ct);
            if (n is not null) { n.IsRead = true; n.ReadAt = DateTime.UtcNow; }
        }
        else
        {
            await _db.Notifications.Where(n => n.UserId == userId && !n.IsRead)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true).SetProperty(n => n.ReadAt, DateTime.UtcNow), ct);
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(long userId, long notificationId, CancellationToken ct)
    {
        await _db.Notifications.Where(n => n.Id == notificationId && n.UserId == userId).ExecuteDeleteAsync(ct);
    }
}