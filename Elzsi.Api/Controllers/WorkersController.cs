using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Workers;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/workers")]
[Authorize]
public class WorkersController : ControllerBase
{
    private readonly IWorkerService _workers;

    public WorkersController(IWorkerService workers) => _workers = workers;

    [HttpGet]
    [Authorize(Policy = Permissions.WorkersRead)]
    public async Task<ActionResult<PagedResult<WorkerDto>>> List([FromQuery] WorkerListQuery q, CancellationToken ct)
        => Ok(await _workers.ListAsync(q, ct));

    [HttpGet("{id:long}")]
    [Authorize(Policy = Permissions.WorkersRead)]
    public async Task<ActionResult<WorkerDto>> Get(long id, CancellationToken ct)
        => Ok(await _workers.GetAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.WorkersWrite)]
    public async Task<ActionResult<WorkerDto>> Create(CreateWorkerDto dto, CancellationToken ct)
    {
        var created = await _workers.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Permissions.WorkersWrite)]
    public async Task<ActionResult<WorkerDto>> Update(long id, UpdateWorkerDto dto, CancellationToken ct)
        => Ok(await _workers.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/status")]
    [Authorize(Policy = Permissions.WorkersWrite)]
    public async Task<ActionResult<WorkerDto>> ChangeStatus(long id, ChangeWorkerStatusDto dto, CancellationToken ct)
        => Ok(await _workers.ChangeStatusAsync(id, dto, ct));

    [HttpGet("{id:long}/assignments")]
    [Authorize(Policy = Permissions.WorkersRead)]
    public async Task<ActionResult<List<AssignmentDto>>> Assignments(long id, CancellationToken ct)
        => Ok(await _workers.ListAssignmentsAsync(id, ct));

    [HttpPost("{id:long}/assignments")]
    [Authorize(Policy = Permissions.WorkersWrite)]
    public async Task<IActionResult> AddAssignment(long id, AddAssignmentDto dto, CancellationToken ct)
    {
        await _workers.AddAssignmentAsync(id, dto, ct);
        return NoContent();
    }

    [HttpPost("{id:long}/assignments/{assignmentId:long}/end")]
    [Authorize(Policy = Permissions.WorkersWrite)]
    public async Task<IActionResult> EndAssignment(long id, long assignmentId, EndAssignmentDto dto, CancellationToken ct)
    {
        await _workers.EndAssignmentAsync(id, assignmentId, dto, ct);
        return NoContent();
    }
}