using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IAuditRepository
{
    void Add(AuditLog log);
}