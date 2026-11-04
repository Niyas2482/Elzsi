using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Projects;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/projects")]
[Authorize]
public class ProjectsController : ControllerBase
{
    private readonly IProjectService _projects;

    public ProjectsController(IProjectService projects) => _projects = projects;

    [HttpGet]
    [Authorize(Policy = Permissions.ProjectsRead)]
    public async Task<ActionResult<PagedResult<ProjectDto>>> List([FromQuery] ProjectListQuery q, CancellationToken ct)
        => Ok(await _projects.ListAsync(q, ct));

    [HttpGet("{id:long}")]
    [Authorize(Policy = Permissions.ProjectsRead)]
    public async Task<ActionResult<ProjectDto>> Get(long id, CancellationToken ct)
        => Ok(await _projects.GetAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.ProjectsWrite)]
    public async Task<ActionResult<ProjectDto>> Create(CreateProjectDto dto, CancellationToken ct)
    {
        var created = await _projects.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Permissions.ProjectsWrite)]
    public async Task<ActionResult<ProjectDto>> Update(long id, UpdateProjectDto dto, CancellationToken ct)
        => Ok(await _projects.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/status")]
    [Authorize(Policy = Permissions.ProjectsWrite)]
    public async Task<ActionResult<ProjectDto>> ChangeStatus(long id, ChangeStatusDto dto, CancellationToken ct)
        => Ok(await _projects.ChangeStatusAsync(id, dto, ct));

    [HttpGet("{id:long}/members")]
    [Authorize(Policy = Permissions.ProjectsRead)]
    public async Task<ActionResult<List<ProjectMemberDto>>> Members(long id, CancellationToken ct)
        => Ok(await _projects.ListMembersAsync(id, ct));

    [HttpPost("{id:long}/members")]
    [Authorize(Policy = Permissions.ProjectsWrite)]
    public async Task<IActionResult> AddMember(long id, AddProjectMemberDto dto, CancellationToken ct)
    {
        await _projects.AddMemberAsync(id, dto, ct);
        return NoContent();
    }

    [HttpDelete("{id:long}/members/{userId:long}")]
    [Authorize(Policy = Permissions.ProjectsWrite)]
    public async Task<IActionResult> RemoveMember(long id, long userId, CancellationToken ct)
    {
        await _projects.RemoveMemberAsync(id, userId, ct);
        return NoContent();
    }
}