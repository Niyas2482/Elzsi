using System.Linq.Expressions;
using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Clients;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class ClientRepository : IClientRepository
{
    private readonly AppDbContext _db;

    public ClientRepository(AppDbContext db) => _db = db;

    private static readonly Expression<Func<Client, ClientDto>> ToDto = c => new ClientDto
    {
        Id = c.Id,
        Name = c.Name,
        Phone = c.Phone,
        Email = c.Email,
        GstNumber = c.GstNumber,
        IsActive = c.IsActive
    };

    public async Task<PagedResult<ClientDto>> SearchAsync(long orgId, ClientListQuery q, CancellationToken ct)
    {
        var active = q.IsActive ?? true;
        var query = _db.Clients.AsNoTracking().Where(c => c.OrganizationId == orgId && c.IsActive == active);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(c => c.Name.Contains(s) ||
                                     (c.Email != null && c.Email.Contains(s)) ||
                                     (c.Phone != null && c.Phone.Contains(s)));
        }

        IOrderedQueryable<Client> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("createdat", false) => query.OrderBy(c => c.CreatedAt),
            ("createdat", true) => query.OrderByDescending(c => c.CreatedAt),
            (_, true) => query.OrderByDescending(c => c.Name),
            _ => query.OrderBy(c => c.Name)
        };

        return await ordered.ThenBy(c => c.Id).Select(ToDto).ToPagedAsync(q, ct);
    }

    public Task<ClientDto?> GetDtoAsync(long id, long orgId, CancellationToken ct) =>
        _db.Clients.AsNoTracking().Where(c => c.OrganizationId == orgId && c.Id == id).Select(ToDto).FirstOrDefaultAsync(ct);

    public Task<Client?> GetEntityAsync(long id, long orgId, CancellationToken ct) =>
        _db.Clients.FirstOrDefaultAsync(c => c.OrganizationId == orgId && c.Id == id, ct);

    public Task<bool> NameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct) =>
        _db.Clients.AnyAsync(c => c.OrganizationId == orgId && c.Name == name && (excludeId == null || c.Id != excludeId), ct);

    public Task<bool> HasOpenProjectsAsync(long clientId, CancellationToken ct) =>
        _db.Projects.AnyAsync(p => p.ClientId == clientId && p.Status != ProjectStatus.Completed, ct);

    public void Add(Client client) => _db.Clients.Add(client);
    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}