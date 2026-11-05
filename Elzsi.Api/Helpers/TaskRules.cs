using Elzsi.Api.Entities;

namespace Elzsi.Api.Helpers;

public static class TaskRules
{
    /// Which statuses a task can move to right now, for a user with these permissions.
    public static List<TaskItemStatus> NextStatuses(
        TaskItemStatus status, bool isTopLevel, bool hasSubTasks, bool allSubTasksCompleted,
        int progress, bool canWrite, bool canApprove)
    {
        var list = new List<TaskItemStatus>();
        if (!canWrite && !canApprove) return list;

        switch (status)
        {
            case TaskItemStatus.ToDo:
                if (canWrite) list.Add(TaskItemStatus.InProgress);
                break;

            case TaskItemStatus.InProgress:
                if (canWrite)
                {
                    if (progress == 0) list.Add(TaskItemStatus.ToDo);
                    var ready = hasSubTasks ? allSubTasksCompleted : progress == 100;
                    if (ready) list.Add(TaskItemStatus.UnderReview);
                }
                break;

            case TaskItemStatus.UnderReview:
                list.Add(TaskItemStatus.InProgress);                         // return for changes
                if (isTopLevel ? canApprove : canWrite) list.Add(TaskItemStatus.Completed);
                break;
        }
        return list;
    }

    public static string Label(TaskItemStatus s) => s switch
    {
        TaskItemStatus.ToDo => "To do",
        TaskItemStatus.InProgress => "In progress",
        TaskItemStatus.UnderReview => "Under review",
        _ => "Completed"
    };

    public static byte Average(IReadOnlyCollection<int> values) =>
        (byte)Math.Round(values.Sum() / (decimal)values.Count, 0, MidpointRounding.AwayFromZero);
}