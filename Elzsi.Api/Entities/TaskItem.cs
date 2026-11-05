namespace Elzsi.Api.Entities;

public enum TaskItemStatus : byte { ToDo = 0, InProgress = 1, UnderReview = 2, Completed = 3 }

public enum TaskPriority : byte { Low = 0, Medium = 1, High = 2, Critical = 3 }

public class TaskItem
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    // Empty for a main task. Filled for a sub-task.
    public long? ParentTaskId { get; set; }
    public TaskItem? ParentTask { get; set; }
    public List<TaskItem> SubTasks { get; set; } = new();

    public string Title { get; set; } = "";
    public string? Description { get; set; }

    // Exactly one at most: a user (manager or employee) OR a worker (labourer).
    public long? AssigneeUserId { get; set; }
    public User? AssigneeUser { get; set; }
    public long? AssigneeWorkerId { get; set; }
    public Worker? AssigneeWorker { get; set; }

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateOnly? StartDate { get; set; }
    public DateOnly DueDate { get; set; }

    public TaskItemStatus Status { get; set; } = TaskItemStatus.ToDo;
    public byte ProgressPercent { get; set; }        // 0 to 100
    public DateTime? CompletedAt { get; set; }

    public bool IsActive { get; set; } = true;        // false = removed (kept for history)
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}