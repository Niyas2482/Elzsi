using Elzsi.Api.DTOs.Auth;

namespace Elzsi.Api.IServices;

public interface IAuthService
{
    Task<LoginResult> LoginAsync(LoginRequestDto dto, string requiredRole, string ip, CancellationToken ct);
    Task<LoginResult> RefreshAsync(string? refreshToken, string ip, CancellationToken ct);
    Task LogoutAsync(string? refreshToken, CancellationToken ct);
}