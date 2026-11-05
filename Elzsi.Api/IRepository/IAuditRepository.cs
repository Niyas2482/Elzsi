using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IAuditRepository
{
    void Add(AuditLog log);
    Task SaveAsync(CancellationToken ct);
    Task<PagedResult<AuditLogDto>> SearchAsync(long orgId, AuditLogQuery q, CancellationToken ct);
}