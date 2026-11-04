using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Users;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class UserService : IUserService
{
    private readonly IUserRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public UserService(IUserRepository repo, ICurrentUser user, IAuditService audit)
    {
        _repo = repo;
        _user = user;
        _audit = audit;
    }

    public Task<PagedResult<UserDto>> ListAsync(UserListQuery q, CancellationToken ct) =>
        _repo.SearchAsync(_user.OrganizationId, q, ct);

    public async Task<UserDto> CreateAsync(CreateUserDto dto, CancellationToken ct)
    {
        var email = dto.Email.Trim();
        var normalized = email.ToUpperInvariant();

        if (await _repo.EmailExistsAsync(normalized, ct))
            throw new ConflictException("A user with this email already exists.");

        var roleNames = dto.Roles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var roles = await _repo.RolesByNamesAsync(roleNames, ct);
        if (roles.Count != roleNames.Count)
            throw new BusinessRuleException("One or more selected roles do not exist.");

        var user = new User
        {
            OrganizationId = _user.OrganizationId,
            Email = email,
            NormalizedEmail = normalized,
            FullName = dto.FullName.Trim(),
            Phone = dto.Phone.ToNullIfBlank(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password, 12)
        };
        foreach (var role in roles) user.UserRoles.Add(new UserRole { Role = role });

        _repo.Add(user);
        await _repo.SaveAsync(ct);

        // The password is never written to the audit log.
        _audit.Record("UserCreated", "User", user.Id, null, new { user.Email, user.FullName, Roles = roles.Select(r => r.Name) });
        await _repo.SaveAsync(ct);

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            FullName = user.FullName,
            Phone = user.Phone,
            IsActive = user.IsActive,
            Roles = roles.Select(r => r.Name).ToList(),
            CreatedAt = user.CreatedAt
        };
    }

    public async Task SetActiveAsync(long id, bool active, CancellationToken ct)
    {
        if (id == _user.UserId && !active)
            throw new BusinessRuleException("You cannot deactivate your own account.");

        var user = await _repo.GetAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("User not found.");

        if (user.IsActive == active) return;

        if (!active && await _repo.ManagesOpenProjectAsync(id, ct))
            throw new BusinessRuleException("This user is the manager of a project that is not completed. Assign another manager first.");

        user.IsActive = active;
        user.UpdatedAt = DateTime.UtcNow;
        user.SecurityStamp = Guid.NewGuid();   // makes every token this user holds stop working

        if (!active) await _repo.RevokeRefreshTokensAsync(id, DateTime.UtcNow, ct);

        _audit.Record(active ? "UserActivated" : "UserDeactivated", "User", id);
        await _repo.SaveAsync(ct);
    }
}