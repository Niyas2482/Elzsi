using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Auth;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private const string RefreshCookie = "elzsi_refresh";
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth) => _auth = auth;

    private string Ip => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    [HttpPost("admin/login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<LoginResponseDto>> AdminLogin(LoginRequestDto dto, CancellationToken ct)
        => Ok(await DoLogin(dto, Roles.Admin, ct));

    [HttpPost("manager/login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<LoginResponseDto>> ManagerLogin(LoginRequestDto dto, CancellationToken ct)
        => Ok(await DoLogin(dto, Roles.Manager, ct));

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("refresh")]
    public async Task<ActionResult<LoginResponseDto>> Refresh(CancellationToken ct)
    {
        var cookie = Request.Cookies[RefreshCookie];
        if (string.IsNullOrWhiteSpace(cookie)) return NoContent();   // nobody is signed in: not an error

        var result = await _auth.RefreshAsync(cookie, Ip, ct);
        SetCookie(result);
        return Ok(result.Response);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await _auth.LogoutAsync(Request.Cookies[RefreshCookie], ct);
        Response.Cookies.Delete(RefreshCookie, BuildCookieOptions(null));
        return NoContent();
    }

    // ----- Temporary test endpoints. We remove these later. -----

    [HttpGet("whoami")]
    [Authorize]
    public IActionResult WhoAmI() => Ok(new
    {
        UserId = User.FindFirst("sub")?.Value,
        OrganizationId = User.FindFirst("org")?.Value,
        Panel = User.FindFirst("panel")?.Value,
        Roles = User.FindAll("role").Select(c => c.Value)
    });

    [HttpGet("admin/ping")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public IActionResult AdminPing() => Ok("Hello Admin");

    [HttpGet("manager/ping")]
    [Authorize(Policy = PolicyNames.ManagerOnly)]
    public IActionResult ManagerPing() => Ok("Hello Manager");

    // ----- helpers -----

    private async Task<LoginResponseDto> DoLogin(LoginRequestDto dto, string role, CancellationToken ct)
    {
        var result = await _auth.LoginAsync(dto, role, Ip, ct);
        SetCookie(result);
        return result.Response;
    }

    private void SetCookie(LoginResult result) =>
        Response.Cookies.Append(RefreshCookie, result.RefreshToken, BuildCookieOptions(result.RefreshTokenExpiresAt));

    private static CookieOptions BuildCookieOptions(DateTime? expires) => new()
    {
        HttpOnly = true,                  // JavaScript cannot read it
        Secure = true,                    // HTTPS only
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        Expires = expires
    };
}