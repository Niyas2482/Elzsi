using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;

namespace Elzsi.Api.IServices;

public interface ISupplierService
{
    Task<PagedResult<SupplierDto>> ListAsync(SupplierListQuery q, CancellationToken ct);
    Task<SupplierDto> GetAsync(long id, CancellationToken ct);
    Task<SupplierDto> CreateAsync(SaveSupplierDto dto, CancellationToken ct);
    Task<SupplierDto> UpdateAsync(long id, SaveSupplierDto dto, CancellationToken ct);
    Task SetActiveAsync(long id, bool active, CancellationToken ct);
}