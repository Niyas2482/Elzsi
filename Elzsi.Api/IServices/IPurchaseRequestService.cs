using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;

namespace Elzsi.Api.IServices;

public interface IPurchaseRequestService
{
    Task<PagedResult<PurchaseRequestDto>> ListAsync(PurchaseRequestListQuery q, CancellationToken ct);
    Task<PurchaseRequestDto> GetAsync(long id, CancellationToken ct);
    Task<PurchaseRequestDto> CreateAsync(CreatePurchaseRequestDto dto, CancellationToken ct);
    Task<PurchaseRequestDto> UpdateAsync(long id, UpdatePurchaseRequestDto dto, CancellationToken ct);
    Task<PurchaseRequestDto> SubmitAsync(long id, CancellationToken ct);
    Task<PurchaseRequestDto> ApproveAsync(long id, DecidePurchaseRequestDto dto, CancellationToken ct);
    Task<PurchaseRequestDto> RejectAsync(long id, RejectPurchaseRequestDto dto, CancellationToken ct);
    Task<PurchaseRequestDto> ReopenAsync(long id, CancellationToken ct);
    Task<PurchaseRequestDto> CancelAsync(long id, CancelPurchaseRequestDto dto, CancellationToken ct);
    Task DiscardAsync(long id, CancellationToken ct);
}