using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Auth;
using Elzsi.Api.Entities;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class AuthRepository : IAuthRepository
{
    private readonly AppDbContext _db;

    public AuthRepository(AppDbContext db) => _db = db;

    private IQueryable<User> UsersWithRoles() =>
        _db.Users
            .Include(u => u.Organization)
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role);

    public Task<User?> FindUserByEmailAsync(string normalizedEmail, CancellationToken ct) =>
        UsersWithRoles().FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);

    public Task<User?> FindUserByIdAsync(long id, CancellationToken ct) =>
        UsersWithRoles().FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken ct) =>
        _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public Task<List<RefreshToken>> ActiveRefreshTokensAsync(long userId, CancellationToken ct) =>
        _db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(ct);

    public Task<List<AssignedProjectDto>> AssignedProjectsAsync(long organizationId, long userId, CancellationToken ct) =>
        _db.Projects.AsNoTracking()
            .Where(p => p.OrganizationId == organizationId && p.IsActive &&
                        (p.ManagerId == userId || p.Members.Any(m => m.UserId == userId && m.IsActive)))
            .OrderBy(p => p.ProjectName)
            .Select(p => new AssignedProjectDto { Id = p.Id, ProjectCode = p.ProjectCode, ProjectName = p.ProjectName })
            .ToListAsync(ct);

    public void AddRefreshToken(RefreshToken token) => _db.RefreshTokens.Add(token);
    public void AddAudit(AuditLog log) => _db.AuditLogs.Add(log);
    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}