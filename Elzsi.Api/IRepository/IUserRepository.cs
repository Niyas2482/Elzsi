using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Users;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IUserRepository
{
    Task<PagedResult<UserDto>> SearchAsync(long orgId, UserListQuery q, CancellationToken ct);
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct);
    Task<List<Role>> RolesByNamesAsync(IReadOnlyCollection<string> names, CancellationToken ct);
    Task<User?> GetAsync(long id, long orgId, CancellationToken ct);
    Task<UserDto?> GetDtoAsync(long id, long orgId, CancellationToken ct); // Added
    Task<bool> ManagesOpenProjectAsync(long userId, CancellationToken ct);
    Task RevokeRefreshTokensAsync(long userId, DateTime now, CancellationToken ct);
    void Add(User user);
    Task SaveAsync(CancellationToken ct);
    Task<long?> GetFirstAdminIdAsync(long orgId, CancellationToken ct);

}