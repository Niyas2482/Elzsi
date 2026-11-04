using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Users;

namespace Elzsi.Api.IServices;

public interface IUserService
{
    Task<PagedResult<UserDto>> ListAsync(UserListQuery q, CancellationToken ct);
    Task<UserDto> CreateAsync(CreateUserDto dto, CancellationToken ct);
    Task SetActiveAsync(long id, bool active, CancellationToken ct);
}