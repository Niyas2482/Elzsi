using System.Security.Cryptography;
using System.Text;
using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Auth;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

public interface IPasswordResetService
{
    Task RequestResetAsync(ForgotPasswordDto dto, string baseUrl, CancellationToken ct);
    Task ResetAsync(ResetPasswordDto dto, CancellationToken ct);
}

public class PasswordResetService : IPasswordResetService
{
    private readonly AppDbContext _db;
    private readonly IEmailService _email;
    private readonly ILogger<PasswordResetService> _log;
    private const int TokenLifetimeMinutes = 60;

    public PasswordResetService(AppDbContext db, IEmailService email,
        ILogger<PasswordResetService> log)
    { _db = db; _email = email; _log = log; }

    public async Task RequestResetAsync(
        ForgotPasswordDto dto, string baseUrl, CancellationToken ct)
    {
        var email = dto.Email.Trim().ToUpperInvariant();
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.NormalizedEmail == email, ct);

        // Always return silently — never reveal whether the email is registered.
        if (user is null || !user.IsActive)
        {
            _log.LogInformation(
                "Password reset for unknown/inactive email {Email}", dto.Email);
            return;
        }

        // Expire any existing unused tokens for this user.
        await _db.PasswordResetTokens
            .Where(t => t.UserId == user.Id
                     && !t.IsUsed
                     && t.ExpiresAt > DateTime.UtcNow)
            .ExecuteUpdateAsync(
                s => s.SetProperty(t => t.ExpiresAt, DateTime.UtcNow), ct);

        // 32-byte cryptographically random token.
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                         .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var tokenHash = Hash(raw);

        _db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = DateTime.UtcNow.AddMinutes(TokenLifetimeMinutes),
        });
        await _db.SaveChangesAsync(ct);

        // Send to the correct panel based on role.
        var isAdmin = await _db.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .Select(ur => ur.Role.Name)
            .AnyAsync(r => r == "Admin", ct);

        var panel = isAdmin ? "admin" : "manager";
        var link = $"{baseUrl.TrimEnd('/')}/{panel}/reset-password" +
                      $"?token={Uri.EscapeDataString(raw)}";
        var subject = "Reset your ELZSI password";
        var body = $"""
            <p>Hi {user.FullName},</p>
            <p>We received a request to reset your password.
               Click the link below — it expires in {TokenLifetimeMinutes} minutes.</p>
            <p><a href="{link}">Reset my password</a></p>
            <p>If you did not request a reset, ignore this email.
               Your password has not changed.</p>
            <p>– ELZSI System</p>
            """;

        await _email.SendAsync(user.Email, user.FullName, subject, body, ct);
    }

    public async Task ResetAsync(ResetPasswordDto dto, CancellationToken ct)
    {
        var hash = Hash(dto.Token.Trim());
        var token = await _db.PasswordResetTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (token is null || token.IsUsed || token.ExpiresAt <= DateTime.UtcNow)
            throw new BusinessRuleException(
                "This reset link is invalid or has expired. Request a new one.");

        var user = token.User;
        if (!user.IsActive)
            throw new BusinessRuleException(
                "This account is inactive. Contact your administrator.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword, 12);
        user.SecurityStamp = Guid.NewGuid();
        user.UpdatedAt = DateTime.UtcNow;
        token.IsUsed = true;

        // Revoke all refresh tokens so the user must log in fresh.
        await _db.RefreshTokens
            .Where(r => r.UserId == user.Id && r.RevokedAt == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.RevokedAt, DateTime.UtcNow), ct);

        await _db.SaveChangesAsync(ct);
    }

    private static string Hash(string raw)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}