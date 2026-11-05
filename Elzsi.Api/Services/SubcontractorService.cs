using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Subcontractors;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class SubcontractorService : ISubcontractorService
{
    private readonly ISubcontractorRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public SubcontractorService(ISubcontractorRepository repo, ICurrentUser user, IAuditService audit)
    {
        _repo = repo;
        _user = user;
        _audit = audit;
    }

    public Task<PagedResult<SubcontractorDto>> ListAsync(SubcontractorListQuery q, CancellationToken ct) =>
        _repo.SearchAsync(_user.OrganizationId, q, ct);

    public async Task<SubcontractorDto> GetAsync(long id, CancellationToken ct) =>
        await _repo.GetDtoAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Subcontractor not found.");

    public async Task<SubcontractorDto> CreateAsync(SaveSubcontractorDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var name = dto.Name.Trim();

        if (await _repo.NameExistsAsync(orgId, name, null, ct))
            throw new ConflictException($"A subcontractor named '{name}' already exists.");

        var sub = new Subcontractor
        {
            OrganizationId = orgId,
            Name = name,
            ContactPerson = dto.ContactPerson.ToNullIfBlank(),
            Phone = dto.Phone.ToNullIfBlank(),
            Email = dto.Email.ToNullIfBlank(),
            GstNumber = dto.GstNumber.ToNullIfBlank()?.ToUpperInvariant(),
            PanNumber = dto.PanNumber.ToNullIfBlank()?.ToUpperInvariant(),
            Address = dto.Address.ToNullIfBlank(),
            CreatedBy = _user.UserId
        };

        _repo.Add(sub);
        await _repo.SaveAsync(ct);   // the unique index is the final guard against duplicates

        _audit.Record("SubcontractorCreated", "Subcontractor", sub.Id, null, Snapshot(sub));
        await _repo.SaveAsync(ct);

        return await GetAsync(sub.Id, ct);
    }

    public async Task<SubcontractorDto> UpdateAsync(long id, SaveSubcontractorDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var sub = await _repo.GetEntityAsync(id, orgId, ct) ?? throw new NotFoundException("Subcontractor not found.");

        var name = dto.Name.Trim();
        if (await _repo.NameExistsAsync(orgId, name, id, ct))
            throw new ConflictException($"A subcontractor named '{name}' already exists.");

        var old = Snapshot(sub);

        sub.Name = name;
        sub.ContactPerson = dto.ContactPerson.ToNullIfBlank();
        sub.Phone = dto.Phone.ToNullIfBlank();
        sub.Email = dto.Email.ToNullIfBlank();
        sub.GstNumber = dto.GstNumber.ToNullIfBlank()?.ToUpperInvariant();
        sub.PanNumber = dto.PanNumber.ToNullIfBlank()?.ToUpperInvariant();
        sub.Address = dto.Address.ToNullIfBlank();
        sub.UpdatedAt = DateTime.UtcNow;
        sub.UpdatedBy = _user.UserId;

        _audit.Record("SubcontractorUpdated", "Subcontractor", id, old, Snapshot(sub));
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task SetActiveAsync(long id, bool active, CancellationToken ct)
    {
        var sub = await _repo.GetEntityAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Subcontractor not found.");

        if (sub.IsActive == active) return;

        if (!active && await _repo.HasOpenContractsAsync(id, ct))
            throw new BusinessRuleException("This subcontractor still has draft or active contracts. Complete or terminate them first.");

        sub.IsActive = active;
        sub.UpdatedAt = DateTime.UtcNow;
        sub.UpdatedBy = _user.UserId;

        _audit.Record(active ? "SubcontractorActivated" : "SubcontractorDeactivated", "Subcontractor", id);
        await _repo.SaveAsync(ct);
    }

    private static object Snapshot(Subcontractor s) => new
    {
        s.Name,
        s.ContactPerson,
        s.Phone,
        s.Email,
        s.GstNumber,
        s.PanNumber,
        s.Address
    };
}