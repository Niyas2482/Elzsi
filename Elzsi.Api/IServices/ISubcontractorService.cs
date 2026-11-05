using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Subcontractors;

namespace Elzsi.Api.IServices;

public interface ISubcontractorService
{
    Task<PagedResult<SubcontractorDto>> ListAsync(SubcontractorListQuery q, CancellationToken ct);
    Task<SubcontractorDto> GetAsync(long id, CancellationToken ct);
    Task<SubcontractorDto> CreateAsync(SaveSubcontractorDto dto, CancellationToken ct);
    Task<SubcontractorDto> UpdateAsync(long id, SaveSubcontractorDto dto, CancellationToken ct);
    Task SetActiveAsync(long id, bool active, CancellationToken ct);
}