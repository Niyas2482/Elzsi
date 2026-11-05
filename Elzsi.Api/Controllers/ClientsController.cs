using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Clients;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/clients")]
[Authorize]
public class ClientsController : ControllerBase
{
    private readonly IClientService _clients;

    public ClientsController(IClientService clients) => _clients = clients;

    [HttpGet]
    [Authorize(Policy = Permissions.ClientsRead)]
    public async Task<ActionResult<PagedResult<ClientDto>>> List([FromQuery] ClientListQuery q, CancellationToken ct)
        => Ok(await _clients.ListAsync(q, ct));

    [HttpGet("{id:long}")]
    [Authorize(Policy = Permissions.ClientsRead)]
    public async Task<ActionResult<ClientDto>> Get(long id, CancellationToken ct)
        => Ok(await _clients.GetAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.ClientsWrite)]
    public async Task<ActionResult<ClientDto>> Create(SaveClientDto dto, CancellationToken ct)
    {
        var created = await _clients.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Permissions.ClientsWrite)]
    public async Task<ActionResult<ClientDto>> Update(long id, SaveClientDto dto, CancellationToken ct)
        => Ok(await _clients.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/deactivate")]
    [Authorize(Policy = Permissions.ClientsWrite)]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct)
    {
        await _clients.SetActiveAsync(id, false, ct);
        return NoContent();
    }

    [HttpPost("{id:long}/activate")]
    [Authorize(Policy = Permissions.ClientsWrite)]
    public async Task<IActionResult> Activate(long id, CancellationToken ct)
    {
        await _clients.SetActiveAsync(id, true, ct);
        return NoContent();
    }
}