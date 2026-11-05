using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/audit-logs")]
[Authorize(Policy = Permissions.AuditRead)]
public class AuditController : ControllerBase
{
    private readonly IAuditRepository _repo;
    private readonly ICurrentUser _user;

    public AuditController(IAuditRepository repo, ICurrentUser user)
    {
        _repo = repo;
        _user = user;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> List(
        [FromQuery] AuditLogQuery q, CancellationToken ct)
        => Ok(await _repo.SearchAsync(_user.OrganizationId, q, ct));
}