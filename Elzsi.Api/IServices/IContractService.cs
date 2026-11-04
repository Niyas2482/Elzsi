using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Subcontractors;

namespace Elzsi.Api.IServices;

public interface IContractService
{
    Task<PagedResult<ContractDto>> ListAsync(ContractListQuery q, CancellationToken ct);
    Task<ContractDto> GetAsync(long id, CancellationToken ct);
    Task<ContractDto> CreateAsync(CreateContractDto dto, CancellationToken ct);
    Task<ContractDto> UpdateAsync(long id, UpdateContractDto dto, CancellationToken ct);
    Task<ContractDto> ChangeStatusAsync(long id, ChangeContractStatusDto dto, CancellationToken ct);
    Task<ContractDto> UpdateCompletionAsync(long id, UpdateCompletionDto dto, CancellationToken ct);
    Task<List<VariationDto>> VariationsAsync(long id, CancellationToken ct);
    Task<VariationDto> ProposeVariationAsync(long id, ProposeVariationDto dto, CancellationToken ct);
    Task<VariationDto> ApproveVariationAsync(long id, long variationId, ApproveVariationDto dto, CancellationToken ct);
    Task<VariationDto> RejectVariationAsync(long id, long variationId, RejectVariationDto dto, CancellationToken ct);
}