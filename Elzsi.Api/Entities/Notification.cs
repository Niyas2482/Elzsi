namespace Elzsi.Api.Entities;

public enum NotificationType : byte
{
    Info = 0,
    Success = 1,
    Warning = 2,
    Action = 3,   // requires a decision (e.g. expense pending approval)
}

public class Notification
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public long UserId { get; set; }   // who should see this
    public User User { get; set; } = null!;

    public NotificationType Type { get; set; } = NotificationType.Info;
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";

    // Deep link so the user can click through to the relevant record
    public string? LinkUrl { get; set; }
    public string? LinkLabel { get; set; }

    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}