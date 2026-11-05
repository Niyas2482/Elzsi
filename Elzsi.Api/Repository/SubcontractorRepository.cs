using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Subcontractors;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class SubcontractorRepository : ISubcontractorRepository
{
    private readonly AppDbContext _db;

    public SubcontractorRepository(AppDbContext db) => _db = db;

    private static IQueryable<SubcontractorDto> ToDtos(IQueryable<Subcontractor> query) =>
        query.Select(s => new SubcontractorDto
        {
            Id = s.Id,
            Name = s.Name,
            ContactPerson = s.ContactPerson,
            Phone = s.Phone,
            Email = s.Email,
            GstNumber = s.GstNumber,
            PanNumber = s.PanNumber,
            Address = s.Address,
            IsActive = s.IsActive,
            OpenContracts = s.Contracts.Count(c => c.Status == ContractStatus.Draft || c.Status == ContractStatus.Active)
        });

    public async Task<PagedResult<SubcontractorDto>> SearchAsync(long orgId, SubcontractorListQuery q, CancellationToken ct)
    {
        var active = q.IsActive ?? true;
        var query = _db.Subcontractors.AsNoTracking().Where(s => s.OrganizationId == orgId && s.IsActive == active);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(x => x.Name.Contains(s) ||
                                     (x.ContactPerson != null && x.ContactPerson.Contains(s)) ||
                                     (x.Phone != null && x.Phone.Contains(s)) ||
                                     (x.GstNumber != null && x.GstNumber.Contains(s)));
        }

        IOrderedQueryable<Subcontractor> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("createdat", false) => query.OrderBy(x => x.CreatedAt),
            ("createdat", true) => query.OrderByDescending(x => x.CreatedAt),
            (_, true) => query.OrderByDescending(x => x.Name),
            _ => query.OrderBy(x => x.Name)
        };

        return await ToDtos(ordered.ThenBy(x => x.Id)).ToPagedAsync(q, ct);
    }

    public Task<SubcontractorDto?> GetDtoAsync(long id, long orgId, CancellationToken ct) =>
        ToDtos(_db.Subcontractors.AsNoTracking().Where(s => s.OrganizationId == orgId && s.Id == id)).FirstOrDefaultAsync(ct);

    public Task<Subcontractor?> GetEntityAsync(long id, long orgId, CancellationToken ct) =>
        _db.Subcontractors.FirstOrDefaultAsync(s => s.OrganizationId == orgId && s.Id == id, ct);

    public Task<bool> NameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct) =>
        _db.Subcontractors.AnyAsync(s => s.OrganizationId == orgId && s.Name == name && (excludeId == null || s.Id != excludeId), ct);

    public Task<bool> HasOpenContractsAsync(long subcontractorId, CancellationToken ct) =>
        _db.SubcontractContracts.AnyAsync(c => c.SubcontractorId == subcontractorId &&
            (c.Status == ContractStatus.Draft || c.Status == ContractStatus.Active), ct);

    public void Add(Subcontractor subcontractor) => _db.Subcontractors.Add(subcontractor);
    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}