using Elzsi.Api.Data;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class SecurityRepository : ISecurityRepository
{
    private readonly AppDbContext _db;

    public SecurityRepository(AppDbContext db) => _db = db;

    public Task<UserSecurityState?> GetUserStateAsync(long userId, CancellationToken ct) =>
        _db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserSecurityState(u.IsActive, u.SecurityStamp, u.Organization.IsActive))
            .FirstOrDefaultAsync(ct);

    public Task<bool> HasPermissionAsync(long userId, string permission, CancellationToken ct) =>
        _db.UserRoles
            .Where(ur => ur.UserId == userId)
            .AnyAsync(ur => ur.Role.RolePermissions.Any(rp => rp.Permission.Code == permission), ct);

    public Task<List<string>> PermissionCodesAsync(long userId, CancellationToken ct) =>
        _db.UserRoles
            .Where(ur => ur.UserId == userId)
            .SelectMany(ur => ur.Role.RolePermissions.Select(rp => rp.Permission.Code))
            .Distinct()
            .OrderBy(code => code)
            .ToListAsync(ct);
}