using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public sealed record MaterialUnitInfo(long Id, string Code, string Name, long UnitId, string UnitCode, int UnitDecimals, bool IsActive);

// Purchase requests and their quotations.
public interface IProcurementRepository
{
    // ---- requests (all scoped to the user's projects) ----
    Task<PagedResult<PurchaseRequestDto>> SearchRequestsAsync(DataScope scope, PurchaseRequestListQuery q, CancellationToken ct);
    Task<PurchaseRequestDto?> GetRequestDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<PurchaseRequest?> GetRequestEntityAsync(long id, DataScope scope, bool withLines, CancellationToken ct);
    Task<Dictionary<long, MaterialUnitInfo>> GetMaterialsAsync(long orgId, IReadOnlyCollection<long> ids, CancellationToken ct);
    void AddRequest(PurchaseRequest request);
    void RemoveRequest(PurchaseRequest request);
    void RemoveRequestLine(PurchaseRequestLine line);
    void SetOriginalRowVersion(PurchaseRequest request, byte[] rowVersion);

    // ---- quotations ----
    Task<List<QuotationDto>> QuotationsForRequestAsync(long requestId, DataScope scope, CancellationToken ct);
    Task<QuotationDto?> GetQuotationDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<Quotation?> GetQuotationEntityAsync(long id, DataScope scope, bool withLines, CancellationToken ct);
    Task<bool> QuotationExistsAsync(long requestId, long supplierId, long? excludeId, CancellationToken ct);
    Task<List<Quotation>> SelectedQuotationsAsync(long requestId, CancellationToken ct);
    void AddQuotation(Quotation quotation);
    void RemoveQuotation(Quotation quotation);
    void RemoveQuotationLine(QuotationLine line);
    void SetOriginalRowVersion(Quotation quotation, byte[] rowVersion);

    Task SaveAsync(CancellationToken ct);
}