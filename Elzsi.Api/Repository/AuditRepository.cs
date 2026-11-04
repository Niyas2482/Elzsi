using Elzsi.Api.Data;
using Elzsi.Api.Entities;
using Elzsi.Api.IRepository;

namespace Elzsi.Api.Repository;

public class AuditRepository : IAuditRepository
{
    private readonly AppDbContext _db;

    public AuditRepository(AppDbContext db) => _db = db;

    public void Add(AuditLog log) => _db.AuditLogs.Add(log);
}