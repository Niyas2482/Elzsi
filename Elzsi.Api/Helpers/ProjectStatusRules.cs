using Elzsi.Api.Entities;

namespace Elzsi.Api.Helpers;

public static class ProjectStatusRules
{
    private static readonly Dictionary<ProjectStatus, ProjectStatus[]> Allowed = new()
    {
        [ProjectStatus.Planning] = new[] { ProjectStatus.InProgress, ProjectStatus.OnHold },
        [ProjectStatus.InProgress] = new[] { ProjectStatus.OnHold, ProjectStatus.Delayed, ProjectStatus.Completed },
        [ProjectStatus.OnHold] = new[] { ProjectStatus.InProgress },
        [ProjectStatus.Delayed] = new[] { ProjectStatus.InProgress, ProjectStatus.OnHold, ProjectStatus.Completed },
        [ProjectStatus.Completed] = Array.Empty<ProjectStatus>()
    };

    public static bool CanChange(ProjectStatus from, ProjectStatus to) =>
        Allowed.TryGetValue(from, out var list) && list.Contains(to);
}