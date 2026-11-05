using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface ISupplierRepository
{
    Task<PagedResult<SupplierDto>> SearchAsync(long orgId, SupplierListQuery q, CancellationToken ct);
    Task<SupplierDto?> GetDtoAsync(long id, long orgId, CancellationToken ct);
    Task<Supplier?> GetEntityAsync(long id, long orgId, CancellationToken ct);
    Task<bool> NameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct);
    void Add(Supplier supplier);
    Task SaveAsync(CancellationToken ct);
}