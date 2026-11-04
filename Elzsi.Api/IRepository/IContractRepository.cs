using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Subcontractors;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IContractRepository
{
    // ---- reads (all scoped to the user's projects) ----
    Task<PagedResult<ContractDto>> SearchAsync(DataScope scope, DateOnly today, ContractListQuery q, CancellationToken ct);
    Task<ContractDto?> GetDtoAsync(long id, DataScope scope, DateOnly today, CancellationToken ct);
    Task<SubcontractContract?> GetEntityAsync(long id, DataScope scope, CancellationToken ct);
    Task<List<VariationDto>> VariationsAsync(long contractId, CancellationToken ct);

    // ---- variation helpers ----
    Task<ContractVariation?> GetVariationAsync(long variationId, long contractId, CancellationToken ct);
    Task<decimal> ApprovedTotalAsync(long contractId, CancellationToken ct);
    Task<int> NextVariationNumberAsync(long contractId, CancellationToken ct);

    // ---- checks ----
    Task<bool> SubcontractorUsableAsync(long orgId, long subcontractorId, CancellationToken ct);

    // ---- writes ----
    void Add(SubcontractContract contract);
    void AddVariation(ContractVariation variation);
    void SetOriginalRowVersion(SubcontractContract contract, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}