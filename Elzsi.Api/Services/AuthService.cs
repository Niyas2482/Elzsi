using Elzsi.Api.Configurations;
using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Auth;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.Extensions.Options;

namespace Elzsi.Api.Services;

public class AuthService : IAuthService
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    // Used when the email does not exist, so the response time looks the same as a real login.
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("not-a-real-password", 12);

    private readonly IAuthRepository _repo;
    private readonly ISecurityRepository _security;
    private readonly ITokenService _tokens;
    private readonly JwtOptions _jwt;

    public AuthService(IAuthRepository repo, ISecurityRepository security, ITokenService tokens, IOptions<JwtOptions> jwt)
    {
        _repo = repo;
        _security = security;
        _tokens = tokens;
        _jwt = jwt.Value;
    }

    public async Task<LoginResult> LoginAsync(LoginRequestDto dto, string requiredRole, string ip, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var normalized = dto.Email.Trim().ToUpperInvariant();

        var user = await _repo.FindUserByEmailAsync(normalized, ct);

        // 1. Unknown email: same generic error, no hint.
        if (user is null)
        {
            BCrypt.Net.BCrypt.Verify(dto.Password, DummyHash);
            await AuditAsync("LoginFailed", null, ip, $"panel={requiredRole}", ct);
            throw InvalidCredentials();
        }

        // 2. Locked account: same generic error.
        if (user.LockoutEndUtc > now)
        {
            await AuditAsync("LoginBlockedLocked", user, ip, $"panel={requiredRole}", ct);
            throw InvalidCredentials();
        }

        // 3. Wrong password: count it, lock after 5.
        if (!BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.LockoutEndUtc = now.Add(LockDuration);
                user.FailedLoginCount = 0;
            }
            await AuditAsync("LoginFailed", user, ip, $"panel={requiredRole}", ct);
            throw InvalidCredentials();
        }

        // 4. Account or company switched off.
        if (!user.IsActive || !user.Organization.IsActive)
        {
            await AuditAsync("LoginBlockedInactive", user, ip, $"panel={requiredRole}", ct);
            throw InvalidCredentials();
        }

        // 5. Password is correct, now check the role for this panel.
        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        if (!roles.Contains(requiredRole))
        {
            await AuditAsync("LoginWrongPanel", user, ip, $"panel={requiredRole}", ct);
            throw new ForbiddenException("You do not have access to this panel.");
        }

        // 6. Success.
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        user.LastLoginAt = now;

        var result = await CreateSessionAsync(user, roles, requiredRole, ip, ct);
        await AuditAsync("LoginSuccess", user, ip, $"panel={requiredRole}", ct);   // also saves the refresh token
        return result;
    }

    public async Task<LoginResult> RefreshAsync(string? refreshToken, string ip, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new UnauthorizedException("Session expired. Please sign in again.");

        var hash = _tokens.Hash(refreshToken);
        var stored = await _repo.FindRefreshTokenAsync(hash, ct);
        if (stored is null)
            throw new UnauthorizedException("Session expired. Please sign in again.");

        // An old token was used again: someone may have stolen it. Sign out every device.
        if (stored.RevokedAt != null)
        {
            foreach (var t in await _repo.ActiveRefreshTokensAsync(stored.UserId, ct)) t.RevokedAt = now;
            await AuditAsync("RefreshTokenReuseDetected", null, ip, $"userId={stored.UserId}", ct);
            throw new UnauthorizedException("Session expired. Please sign in again.");
        }

        if (stored.ExpiresAt <= now)
            throw new UnauthorizedException("Session expired. Please sign in again.");

        var user = await _repo.FindUserByIdAsync(stored.UserId, ct);
        if (user is null || !user.IsActive || !user.Organization.IsActive)
        {
            stored.RevokedAt = now;
            await _repo.SaveAsync(ct);
            throw new UnauthorizedException("Session expired. Please sign in again.");
        }

        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        if (!roles.Contains(stored.Panel))
        {
            stored.RevokedAt = now;
            await _repo.SaveAsync(ct);
            throw new UnauthorizedException("Session expired. Please sign in again.");
        }

        stored.RevokedAt = now;   // each refresh token works only once
        var result = await CreateSessionAsync(user, roles, stored.Panel, ip, ct);
        await _repo.SaveAsync(ct);
        return result;
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return;

        var stored = await _repo.FindRefreshTokenAsync(_tokens.Hash(refreshToken), ct);
        if (stored is { RevokedAt: null })
        {
            stored.RevokedAt = DateTime.UtcNow;
            await _repo.SaveAsync(ct);
        }
    }

    // ---------- helpers ----------

    private static UnauthorizedException InvalidCredentials() => new("Invalid email or password.");

    private async Task<LoginResult> CreateSessionAsync(User user, List<string> roles, string panel, string ip, CancellationToken ct)
    {
        var (accessToken, expiresAt) = _tokens.CreateAccessToken(user, roles, panel);
        var (rawRefresh, refreshHash) = _tokens.CreateRefreshToken();
        var refreshExpires = DateTime.UtcNow.AddDays(_jwt.RefreshTokenDays);

        _repo.AddRefreshToken(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            Panel = panel,
            ExpiresAt = refreshExpires,
            CreatedByIp = ip
        });

        var permissions = await _security.PermissionCodesAsync(user.Id, ct);

        List<AssignedProjectDto>? projects = null;
        if (panel == Roles.Manager)
            projects = await _repo.AssignedProjectsAsync(user.OrganizationId, user.Id, ct);

        var response = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiresAt,
            User = new UserInfoDto
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                OrganizationId = user.OrganizationId,
                OrganizationName = user.Organization.Name
            },
            Roles = roles,
            Permissions = permissions,
            AssignedProjects = projects
        };

        return new LoginResult(response, rawRefresh, refreshExpires);
    }

    // Adds an audit row and saves everything pending (user changes, tokens, audit).
    private async Task AuditAsync(string action, User? user, string ip, string? details, CancellationToken ct)
    {
        _repo.AddAudit(new AuditLog
        {
            OrganizationId = user?.OrganizationId,
            UserId = user?.Id,
            Action = action,
            EntityType = "User",
            EntityId = user?.Id.ToString(),
            NewValues = details,          // never passwords or tokens
            IpAddress = ip
        });
        await _repo.SaveAsync(ct);
    }
}