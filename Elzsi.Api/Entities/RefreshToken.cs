namespace Elzsi.Api.Entities;

public class RefreshToken
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public User User { get; set; } = null!;

    public string TokenHash { get; set; } = "";   // we store only a hash, never the token
    public string Panel { get; set; } = "";       // "Admin" or "Manager"
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedByIp { get; set; }
    public DateTime? RevokedAt { get; set; }
}