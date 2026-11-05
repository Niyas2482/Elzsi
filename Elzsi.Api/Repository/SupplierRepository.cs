using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class SupplierRepository : ISupplierRepository
{
    private readonly AppDbContext _db;

    public SupplierRepository(AppDbContext db) => _db = db;

    private IQueryable<SupplierDto> ToDtos(IQueryable<Supplier> query) =>
        query.Select(s => new SupplierDto
        {
            Id = s.Id,
            Name = s.Name,
            ContactPerson = s.ContactPerson,
            Phone = s.Phone,
            Email = s.Email,
            GstNumber = s.GstNumber,
            PanNumber = s.PanNumber,
            Address = s.Address,
            PaymentTermsDays = s.PaymentTermsDays,
            IsActive = s.IsActive,
            QuotationCount = _db.Quotations.Count(q => q.SupplierId == s.Id)
        });

    public Task<PagedResult<SupplierDto>> SearchAsync(long orgId, SupplierListQuery q, CancellationToken ct)
    {
        var active = q.IsActive ?? true;
        var query = _db.Suppliers.AsNoTracking().Where(s => s.OrganizationId == orgId && s.IsActive == active);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(x => x.Name.Contains(s) || (x.ContactPerson != null && x.ContactPerson.Contains(s)) ||
                                     (x.Phone != null && x.Phone.Contains(s)) || (x.GstNumber != null && x.GstNumber.Contains(s)));
        }

        IOrderedQueryable<Supplier> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("createdat", false) => query.OrderBy(x => x.CreatedAt),
            ("createdat", true) => query.OrderByDescending(x => x.CreatedAt),
            (_, true) => query.OrderByDescending(x => x.Name),
            _ => query.OrderBy(x => x.Name)
        };

        return ToDtos(ordered.ThenBy(x => x.Id)).ToPagedAsync(q, ct);
    }

    public Task<SupplierDto?> GetDtoAsync(long id, long orgId, CancellationToken ct) =>
        ToDtos(_db.Suppliers.AsNoTracking().Where(s => s.Id == id && s.OrganizationId == orgId)).FirstOrDefaultAsync(ct);

    public Task<Supplier?> GetEntityAsync(long id, long orgId, CancellationToken ct) =>
        _db.Suppliers.FirstOrDefaultAsync(s => s.Id == id && s.OrganizationId == orgId, ct);

    public Task<bool> NameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct) =>
        _db.Suppliers.AnyAsync(s => s.OrganizationId == orgId && s.Name == name && (excludeId == null || s.Id != excludeId), ct);

    public void Add(Supplier supplier) => _db.Suppliers.Add(supplier);

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}