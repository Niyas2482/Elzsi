using Elzsi.Api.IRepository;
using Microsoft.AspNetCore.Authorization;

namespace Elzsi.Api.Authorization;

public class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly ISecurityRepository _security;

    public PermissionHandler(ISecurityRepository security) => _security = security;

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (!long.TryParse(context.User.FindFirst("sub")?.Value, out var userId)) return;

        // Read from the database every time, so a changed permission works immediately.
        if (await _security.HasPermissionAsync(userId, requirement.Permission, CancellationToken.None))
            context.Succeed(requirement);
    }
}