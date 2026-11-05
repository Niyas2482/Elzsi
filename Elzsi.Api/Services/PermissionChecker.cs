using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class PermissionChecker : IPermissionChecker
{
    private readonly ISecurityRepository _security;
    private readonly ICurrentUser _user;
    private HashSet<string>? _codes;      // loaded once per request

    public PermissionChecker(ISecurityRepository security, ICurrentUser user)
    {
        _security = security;
        _user = user;
    }

    public async Task<bool> HasAsync(string permission, CancellationToken ct = default)
    {
        _codes ??= (await _security.PermissionCodesAsync(_user.UserId, ct)).ToHashSet();
        return _codes.Contains(permission);
    }
}