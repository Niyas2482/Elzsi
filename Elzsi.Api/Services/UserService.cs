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

    private readonly System.Text.RegularExpressions.Regex _pwRegex =
        new(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{8,}$");

    public UserService(IUserRepository repo, ICurrentUser user, IAuditService audit)
    {
        _repo = repo;
        _user = user;
        _audit = audit;
    }

    public Task<PagedResult<UserDto>> ListAsync(UserListQuery q, CancellationToken ct) =>
        _repo.SearchAsync(_user.OrganizationId, q, ct);

    public async Task<UserDto> GetByIdAsync(long id, CancellationToken ct)
    {
        var dto = await _repo.GetDtoAsync(id, _user.OrganizationId, ct)
            ?? throw new NotFoundException("User not found.");
        return dto;
    }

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

        _audit.Record("UserCreated", "User", user.Id, null,
            new { user.Email, user.FullName, Roles = roles.Select(r => r.Name) });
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

    public async Task<UserDto> UpdateAsync(long id, UpdateUserDto dto, CancellationToken ct)
    {
        // Validate password strength if a new password is being set
        if (!string.IsNullOrWhiteSpace(dto.NewPassword) && !_pwRegex.IsMatch(dto.NewPassword))
            throw new BusinessRuleException(
                "Password needs 8+ characters, upper and lowercase, a number, and a special character.");

        var user = await _repo.GetAsync(id, _user.OrganizationId, ct)
            ?? throw new NotFoundException("User not found.");

        // Email change — check for duplicates
        var email = dto.Email.Trim();
        var normalized = email.ToUpperInvariant();
        if (!string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            if (await _repo.EmailExistsAsync(normalized, ct))
                throw new ConflictException("A user with this email already exists.");
            user.Email = email;
            user.NormalizedEmail = normalized;
        }

        user.FullName = dto.FullName.Trim();
        user.Phone = dto.Phone.ToNullIfBlank();
        user.IsActive = dto.IsActive;
        user.UpdatedAt = DateTime.UtcNow;

        // Change password only when a new one is supplied
        if (!string.IsNullOrWhiteSpace(dto.NewPassword))
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword, 12);
            user.SecurityStamp = Guid.NewGuid();   // invalidates all existing tokens
            await _repo.RevokeRefreshTokensAsync(id, DateTime.UtcNow, ct);
        }

        _audit.Record("UserUpdated", "User", user.Id, null, new { user.Email, user.FullName });
        await _repo.SaveAsync(ct);

        return await _repo.GetDtoAsync(id, _user.OrganizationId, ct)
            ?? throw new NotFoundException("User not found.");
    }

    public async Task SetActiveAsync(long id, bool active, CancellationToken ct)
    {
        if (id == _user.UserId && !active)
            throw new BusinessRuleException("You cannot deactivate your own account.");

        var user = await _repo.GetAsync(id, _user.OrganizationId, ct)
            ?? throw new NotFoundException("User not found.");

        if (user.IsActive == active) return;

        if (!active && await _repo.ManagesOpenProjectAsync(id, ct))
            throw new BusinessRuleException(
                "This user is the manager of a project that is not completed. Assign another manager first.");

        user.IsActive = active;
        user.UpdatedAt = DateTime.UtcNow;
        user.SecurityStamp = Guid.NewGuid();

        if (!active) await _repo.RevokeRefreshTokensAsync(id, DateTime.UtcNow, ct);

        _audit.Record(active ? "UserActivated" : "UserDeactivated", "User", id);
        await _repo.SaveAsync(ct);
    }
}