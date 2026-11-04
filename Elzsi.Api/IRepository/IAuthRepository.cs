using Elzsi.Api.DTOs.Auth;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IAuthRepository
{
    Task<User?> FindUserByEmailAsync(string normalizedEmail, CancellationToken ct);
    Task<User?> FindUserByIdAsync(long id, CancellationToken ct);
    Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken ct);
    Task<List<RefreshToken>> ActiveRefreshTokensAsync(long userId, CancellationToken ct);
    Task<List<AssignedProjectDto>> AssignedProjectsAsync(long organizationId, long userId, CancellationToken ct);
    void AddRefreshToken(RefreshToken token);
    void AddAudit(AuditLog log);
    Task SaveAsync(CancellationToken ct);
}