using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Tasks;

public abstract class TaskBodyDto
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateOnly? StartDate { get; set; }
    public DateOnly DueDate { get; set; }

    // A main task needs a manager (AssigneeUserId). A sub-task takes a worker OR an employee, or neither.
    public long? AssigneeUserId { get; set; }
    public long? AssigneeWorkerId { get; set; }
}

public class CreateTaskDto : TaskBodyDto
{
    public long ProjectId { get; set; }
    public long? ParentTaskId { get; set; }      // set it to create a sub-task
}

public class UpdateTaskDto : TaskBodyDto
{
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ChangeTaskStatusDto
{
    public TaskItemStatus Status { get; set; }
}

public class UpdateTaskProgressDto
{
    public int ProgressPercent { get; set; }
}

public class TaskDto
{
    public long Id { get; set; }
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public bool ProjectCompleted { get; set; }

    public long? ParentTaskId { get; set; }
    public string? ParentTitle { get; set; }
    public TaskItemStatus? ParentStatus { get; set; }

    public string Title { get; set; } = "";
    public string? Description { get; set; }

    public long? AssigneeUserId { get; set; }
    public long? AssigneeWorkerId { get; set; }
    public string? AssigneeName { get; set; }
    public string? AssigneeKind { get; set; }        // "User", "Worker" or empty
    public string? AssigneeDetail { get; set; }      // a worker's trade

    public TaskPriority Priority { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly DueDate { get; set; }
    public TaskItemStatus Status { get; set; }
    public int ProgressPercent { get; set; }
    public bool IsOverdue { get; set; }
    public DateTime? CompletedAt { get; set; }

    public int SubTaskCount { get; set; }
    public int SubTasksDone { get; set; }

    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    // Worked out by the server for the current user, so the screens never guess.
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanAddSubTask { get; set; }
    public bool CanUpdateProgress { get; set; }
    public List<TaskItemStatus> AllowedNext { get; set; } = new();
}

public class TaskOptionDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string? Detail { get; set; }
}

public class AssigneeOptionsDto
{
    public List<TaskOptionDto> Managers { get; set; } = new();     // only filled for admins
    public List<TaskOptionDto> Workers { get; set; } = new();
    public List<TaskOptionDto> Employees { get; set; } = new();
}

public class TaskSummaryDto
{
    public int Total { get; set; }
    public int ToDo { get; set; }
    public int InProgress { get; set; }
    public int UnderReview { get; set; }
    public int Completed { get; set; }
    public int Overdue { get; set; }
}

public class TaskListQuery : PagedQuery
{
    public long? ProjectId { get; set; }
    public TaskItemStatus? Status { get; set; }
    public TaskPriority? Priority { get; set; }
    public bool? TopLevel { get; set; }      // true: main tasks only, false: sub-tasks only
    public long? ParentTaskId { get; set; }
    public bool? Mine { get; set; }          // assigned to me
    public bool? Overdue { get; set; }
}