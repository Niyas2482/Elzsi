using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

public class SupplierService : ISupplierService
{
    private readonly ISupplierRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public SupplierService(ISupplierRepository repo, ICurrentUser user, IAuditService audit)
    {
        _repo = repo;
        _user = user;
        _audit = audit;
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public Task<PagedResult<SupplierDto>> ListAsync(SupplierListQuery q, CancellationToken ct) =>
        _repo.SearchAsync(_user.OrganizationId, q, ct);

    public async Task<SupplierDto> GetAsync(long id, CancellationToken ct) =>
        await _repo.GetDtoAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Supplier not found.");

    public async Task<SupplierDto> CreateAsync(SaveSupplierDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var name = dto.Name.Trim();

        if (await _repo.NameExistsAsync(orgId, name, null, ct))
            throw new ConflictException($"A supplier named '{name}' already exists.");

        var supplier = new Supplier
        {
            OrganizationId = orgId,
            Name = name,
            ContactPerson = Clean(dto.ContactPerson),
            Phone = Clean(dto.Phone),
            Email = Clean(dto.Email),
            GstNumber = Clean(dto.GstNumber)?.ToUpperInvariant(),
            PanNumber = Clean(dto.PanNumber)?.ToUpperInvariant(),
            Address = Clean(dto.Address),
            PaymentTermsDays = dto.PaymentTermsDays,
            CreatedBy = _user.UserId
        };

        _repo.Add(supplier);
        try
        {
            await _repo.SaveAsync(ct);                   // the unique index is the final guard against duplicates
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException($"A supplier named '{name}' already exists.");
        }

        _audit.Record("SupplierCreated", "Supplier", supplier.Id, null, Snapshot(supplier));
        await _repo.SaveAsync(ct);
        return await GetAsync(supplier.Id, ct);
    }

    public async Task<SupplierDto> UpdateAsync(long id, SaveSupplierDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var supplier = await _repo.GetEntityAsync(id, orgId, ct) ?? throw new NotFoundException("Supplier not found.");

        var name = dto.Name.Trim();
        if (await _repo.NameExistsAsync(orgId, name, id, ct))
            throw new ConflictException($"A supplier named '{name}' already exists.");

        var old = Snapshot(supplier);
        supplier.Name = name;
        supplier.ContactPerson = Clean(dto.ContactPerson);
        supplier.Phone = Clean(dto.Phone);
        supplier.Email = Clean(dto.Email);
        supplier.GstNumber = Clean(dto.GstNumber)?.ToUpperInvariant();
        supplier.PanNumber = Clean(dto.PanNumber)?.ToUpperInvariant();
        supplier.Address = Clean(dto.Address);
        supplier.PaymentTermsDays = dto.PaymentTermsDays;
        supplier.UpdatedAt = DateTime.UtcNow;
        supplier.UpdatedBy = _user.UserId;

        _audit.Record("SupplierUpdated", "Supplier", id, old, Snapshot(supplier));
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    // Switching a supplier off only stops NEW use. Quotations and orders that already exist keep working.
    public async Task SetActiveAsync(long id, bool active, CancellationToken ct)
    {
        var supplier = await _repo.GetEntityAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Supplier not found.");
        if (supplier.IsActive == active) return;

        supplier.IsActive = active;
        supplier.UpdatedAt = DateTime.UtcNow;
        supplier.UpdatedBy = _user.UserId;
        _audit.Record(active ? "SupplierActivated" : "SupplierDeactivated", "Supplier", id);
        await _repo.SaveAsync(ct);
    }

    private static object Snapshot(Supplier s) => new
    {
        s.Name,
        s.ContactPerson,
        s.Phone,
        s.Email,
        s.GstNumber,
        s.PanNumber,
        s.PaymentTermsDays,
        s.IsActive
    };
}