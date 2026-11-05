using Elzsi.Api.Constants;
using Elzsi.Api.Exceptions;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public CurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

    public long UserId => ReadLong("sub");
    public long OrganizationId => ReadLong("org");

    public bool IsAdmin =>
        _accessor.HttpContext?.User.Claims.Any(c => c.Type == "role" && c.Value == Roles.Admin) ?? false;

    public string? IpAddress => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    private long ReadLong(string claim) =>
        long.TryParse(_accessor.HttpContext?.User.FindFirst(claim)?.Value, out var value)
            ? value
            : throw new UnauthorizedException();
}