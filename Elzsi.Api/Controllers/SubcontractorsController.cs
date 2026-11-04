using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Subcontractors;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/subcontractors")]
[Authorize]
public class SubcontractorsController : ControllerBase
{
    private readonly ISubcontractorService _subs;

    public SubcontractorsController(ISubcontractorService subs) => _subs = subs;

    [HttpGet]
    [Authorize(Policy = Permissions.SubcontractorsRead)]
    public async Task<ActionResult<PagedResult<SubcontractorDto>>> List([FromQuery] SubcontractorListQuery q, CancellationToken ct)
        => Ok(await _subs.ListAsync(q, ct));

    [HttpGet("{id:long}")]
    [Authorize(Policy = Permissions.SubcontractorsRead)]
    public async Task<ActionResult<SubcontractorDto>> Get(long id, CancellationToken ct)
        => Ok(await _subs.GetAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.SubcontractorsWrite)]
    public async Task<ActionResult<SubcontractorDto>> Create(SaveSubcontractorDto dto, CancellationToken ct)
    {
        var created = await _subs.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Permissions.SubcontractorsWrite)]
    public async Task<ActionResult<SubcontractorDto>> Update(long id, SaveSubcontractorDto dto, CancellationToken ct)
        => Ok(await _subs.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/deactivate")]
    [Authorize(Policy = Permissions.SubcontractorsWrite)]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct)
    {
        await _subs.SetActiveAsync(id, false, ct);
        return NoContent();
    }

    [HttpPost("{id:long}/activate")]
    [Authorize(Policy = Permissions.SubcontractorsWrite)]
    public async Task<IActionResult> Activate(long id, CancellationToken ct)
    {
        await _subs.SetActiveAsync(id, true, ct);
        return NoContent();
    }
}