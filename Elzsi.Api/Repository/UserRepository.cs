using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Users;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class UserRepository : IUserRepository
{
    private readonly AppDbContext _db;

    public UserRepository(AppDbContext db) => _db = db;

    public async Task<PagedResult<UserDto>> SearchAsync(long orgId, UserListQuery q, CancellationToken ct)
    {
        var query = _db.Users.AsNoTracking().Where(u => u.OrganizationId == orgId);

        if (q.IsActive.HasValue) query = query.Where(u => u.IsActive == q.IsActive.Value);
        if (!string.IsNullOrWhiteSpace(q.Role)) query = query.Where(u => u.UserRoles.Any(ur => ur.Role.Name == q.Role));

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(u => u.FullName.Contains(s) || u.Email.Contains(s));
        }

        IOrderedQueryable<User> ordered = q.Descending
            ? query.OrderByDescending(u => u.FullName)
            : query.OrderBy(u => u.FullName);

        return await ordered.ThenBy(u => u.Id).Select(u => new UserDto
        {
            Id = u.Id,
            Email = u.Email,
            FullName = u.FullName,
            Phone = u.Phone,
            IsActive = u.IsActive,
            Roles = u.UserRoles.Select(ur => ur.Role.Name).ToList(),
            LastLoginAt = u.LastLoginAt,
            CreatedAt = u.CreatedAt
        }).ToPagedAsync(q, ct);
    }

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct) =>
        _db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, ct);

    public Task<List<Role>> RolesByNamesAsync(IReadOnlyCollection<string> names, CancellationToken ct)
    {
        var list = names.ToList();
        return _db.Roles.Where(r => list.Contains(r.Name)).ToListAsync(ct);
    }

    public Task<User?> GetAsync(long id, long orgId, CancellationToken ct) =>
        _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.OrganizationId == orgId, ct);

    public Task<UserDto?> GetDtoAsync(long id, long orgId, CancellationToken ct) =>
        _db.Users
            .AsNoTracking()
            .Where(u => u.Id == id && u.OrganizationId == orgId)
            .Select(u => new UserDto
            {
                Id = u.Id,
                Email = u.Email,
                FullName = u.FullName,
                Phone = u.Phone,
                IsActive = u.IsActive,
                Roles = u.UserRoles.Select(ur => ur.Role.Name).ToList(),
                LastLoginAt = u.LastLoginAt,
                CreatedAt = u.CreatedAt
            })
            .FirstOrDefaultAsync(ct);

    public Task<bool> ManagesOpenProjectAsync(long userId, CancellationToken ct) =>
        _db.Projects.AnyAsync(p => p.ManagerId == userId && p.Status != ProjectStatus.Completed, ct);

    public Task RevokeRefreshTokensAsync(long userId, DateTime now, CancellationToken ct) =>
        _db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

    public void Add(User user) => _db.Users.Add(user);
    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);

    public Task<long?> GetFirstAdminIdAsync(long orgId, CancellationToken ct) =>
    _db.UserRoles.AsNoTracking()
        .Where(ur => ur.User.OrganizationId == orgId && ur.Role.NormalizedName == "ADMIN")
        .Select(ur => (long?)ur.UserId)
        .FirstOrDefaultAsync(ct);
}