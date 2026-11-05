using Elzsi.Api.DTOs.Notifications;
using Elzsi.Api.IServices;
using Elzsi.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _svc;
    private readonly ICurrentUser _user;

    public NotificationsController(INotificationService svc, ICurrentUser user)
    { _svc = svc; _user = user; }

    [HttpGet]
    public async Task<ActionResult<NotificationListDto>> List([FromQuery] int page = 1, CancellationToken ct = default)
        => Ok(await _svc.GetForUserAsync(_user.UserId, _user.OrganizationId, Math.Max(page, 1), ct));

    [HttpGet("unread-count")]
    public async Task<ActionResult<int>> UnreadCount(CancellationToken ct)
        => Ok(await _svc.UnreadCountAsync(_user.UserId, ct));

    [HttpPost("{id:long}/read")]
    public async Task<IActionResult> MarkRead(long id, CancellationToken ct)
    { await _svc.MarkReadAsync(_user.UserId, id, ct); return NoContent(); }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    { await _svc.MarkReadAsync(_user.UserId, null, ct); return NoContent(); }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    { await _svc.DeleteAsync(_user.UserId, id, ct); return NoContent(); }
}