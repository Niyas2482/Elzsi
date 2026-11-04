namespace Elzsi.Api.IRepository;

public sealed record UserSecurityState(bool IsActive, Guid SecurityStamp, bool OrganizationActive);

// The checks that run on every request: token validity and permissions.
public interface ISecurityRepository
{
    Task<UserSecurityState?> GetUserStateAsync(long userId, CancellationToken ct);
    Task<bool> HasPermissionAsync(long userId, string permission, CancellationToken ct);
    Task<List<string>> PermissionCodesAsync(long userId, CancellationToken ct);
}