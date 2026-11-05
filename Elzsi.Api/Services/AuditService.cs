using System.Text.Json;
using Elzsi.Api.Entities;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class AuditService : IAuditService
{
    private readonly IAuditRepository _repo;
    private readonly ICurrentUser _user;

    public AuditService(IAuditRepository repo, ICurrentUser user)
    {
        _repo = repo;
        _user = user;
    }

    public void Record(string action, string entityType, long? entityId, object? oldValues = null, object? newValues = null)
    {
        _repo.Add(new AuditLog
        {
            OrganizationId = _user.OrganizationId,
            UserId = _user.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId?.ToString(),
            OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues),
            NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues),
            IpAddress = _user.IpAddress
        });
    }
}