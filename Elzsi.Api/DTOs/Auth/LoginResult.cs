namespace Elzsi.Api.DTOs.Auth;

public record LoginResult(LoginResponseDto Response, string RefreshToken, DateTime RefreshTokenExpiresAt);