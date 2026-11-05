using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Subcontractors;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface ISubcontractorRepository
{
    Task<PagedResult<SubcontractorDto>> SearchAsync(long orgId, SubcontractorListQuery q, CancellationToken ct);
    Task<SubcontractorDto?> GetDtoAsync(long id, long orgId, CancellationToken ct);
    Task<Subcontractor?> GetEntityAsync(long id, long orgId, CancellationToken ct);
    Task<bool> NameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct);
    Task<bool> HasOpenContractsAsync(long subcontractorId, CancellationToken ct);
    void Add(Subcontractor subcontractor);
    Task SaveAsync(CancellationToken ct);
}