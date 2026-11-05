using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Tasks;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// Every endpoint needs tasks.read to get in. The service then checks the exact permission
// for each action (write, assign, approve) and the user's project scope.
[ApiController]
[Route("api/tasks")]
[Authorize(Policy = Permissions.TasksRead)]
public class TasksController : ControllerBase
{
    private readonly ITaskService _tasks;

    public TasksController(ITaskService tasks) => _tasks = tasks;

    [HttpGet]
    public async Task<ActionResult<PagedResult<TaskDto>>> List([FromQuery] TaskListQuery q, CancellationToken ct)
        => Ok(await _tasks.ListAsync(q, ct));

    [HttpGet("summary")]
    public async Task<ActionResult<TaskSummaryDto>> Summary(CancellationToken ct)
        => Ok(await _tasks.SummaryAsync(ct));

    [HttpGet("assignee-options")]
    public async Task<ActionResult<AssigneeOptionsDto>> AssigneeOptions([FromQuery] long projectId, CancellationToken ct)
        => Ok(await _tasks.AssigneeOptionsAsync(projectId, ct));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<TaskDto>> Get(long id, CancellationToken ct)
        => Ok(await _tasks.GetAsync(id, ct));

    [HttpGet("{id:long}/subtasks")]
    public async Task<ActionResult<List<TaskDto>>> SubTasks(long id, CancellationToken ct)
        => Ok(await _tasks.SubTasksAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<TaskDto>> Create(CreateTaskDto dto, CancellationToken ct)
    {
        var created = await _tasks.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<TaskDto>> Update(long id, UpdateTaskDto dto, CancellationToken ct)
        => Ok(await _tasks.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/status")]
    public async Task<ActionResult<TaskDto>> ChangeStatus(long id, ChangeTaskStatusDto dto, CancellationToken ct)
        => Ok(await _tasks.ChangeStatusAsync(id, dto, ct));

    [HttpPost("{id:long}/progress")]
    public async Task<ActionResult<TaskDto>> UpdateProgress(long id, UpdateTaskProgressDto dto, CancellationToken ct)
        => Ok(await _tasks.UpdateProgressAsync(id, dto, ct));

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await _tasks.DeleteAsync(id, ct);
        return NoContent();
    }
}