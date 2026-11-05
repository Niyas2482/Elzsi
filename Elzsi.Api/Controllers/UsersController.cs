using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Users;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly IUserService _users;

    public UsersController(IUserService users) => _users = users;

    [HttpGet]
    [Authorize(Policy = Permissions.UsersRead)]
    public async Task<ActionResult<PagedResult<UserDto>>> List([FromQuery] UserListQuery q, CancellationToken ct)
        => Ok(await _users.ListAsync(q, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.UsersManage)]
    public async Task<ActionResult<UserDto>> Create(CreateUserDto dto, CancellationToken ct)
    {
        var created = await _users.CreateAsync(dto, ct);
        return Created($"/api/users/{created.Id}", created);
    }

    [HttpPost("{id:long}/deactivate")]
    [Authorize(Policy = Permissions.UsersManage)]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct)
    {
        await _users.SetActiveAsync(id, false, ct);
        return NoContent();
    }

    [HttpPost("{id:long}/activate")]
    [Authorize(Policy = Permissions.UsersManage)]
    public async Task<IActionResult> Activate(long id, CancellationToken ct)
    {
        await _users.SetActiveAsync(id, true, ct);
        return NoContent();
    }

    [HttpGet("{id:long}")]
    [Authorize(Policy = Permissions.UsersRead)]
    public async Task<ActionResult<UserDto>> GetById(long id, CancellationToken ct)
        => Ok(await _users.GetByIdAsync(id, ct));

    [HttpPut("{id:long}")]
    [Authorize(Policy = Permissions.UsersManage)]
    public async Task<ActionResult<UserDto>> Update(long id, UpdateUserDto dto, CancellationToken ct)
    => Ok(await _users.UpdateAsync(id, dto, ct));
}