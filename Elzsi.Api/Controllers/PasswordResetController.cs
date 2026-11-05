using Elzsi.Api.DTOs.Auth;
using Elzsi.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class PasswordResetController : ControllerBase
{
    private readonly IPasswordResetService _svc;
    public PasswordResetController(IPasswordResetService svc) => _svc = svc;

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordDto dto, CancellationToken ct)
    {
        var origin = Request.Headers.Origin.FirstOrDefault()
                  ?? Request.Headers.Referer.FirstOrDefault()
                  ?? "http://localhost:4200";
        await _svc.RequestResetAsync(dto, origin, ct);
        return NoContent();
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordDto dto, CancellationToken ct)
    {
        await _svc.ResetAsync(dto, ct);
        return NoContent();
    }
}