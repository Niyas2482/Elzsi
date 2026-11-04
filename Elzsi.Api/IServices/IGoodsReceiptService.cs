using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;

namespace Elzsi.Api.IServices;

// Created = false means the same request key was sent before, and the earlier receipt is returned.
public sealed record GoodsReceiptResult(GoodsReceiptDto Receipt, bool Created);

public interface IGoodsReceiptService
{
    Task<PagedResult<GoodsReceiptDto>> ListAsync(GoodsReceiptListQuery q, CancellationToken ct);
    Task<GoodsReceiptDto> GetAsync(long id, CancellationToken ct);
    Task<GoodsReceiptResult> CreateAsync(long orderId, CreateGoodsReceiptDto dto, CancellationToken ct);
    Task<GoodsReceiptDto> CancelAsync(long id, CancelGoodsReceiptDto dto, CancellationToken ct);
}