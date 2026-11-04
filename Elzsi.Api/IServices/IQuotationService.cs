using Elzsi.Api.DTOs.Purchasing;

namespace Elzsi.Api.IServices;

public interface IQuotationService
{
    Task<List<QuotationDto>> ListAsync(long requestId, CancellationToken ct);
    Task<QuotationDto> GetAsync(long id, CancellationToken ct);
    Task<ComparisonDto> CompareAsync(long requestId, CancellationToken ct);
    Task<QuotationDto> CreateAsync(long requestId, CreateQuotationDto dto, CancellationToken ct);
    Task<QuotationDto> UpdateAsync(long id, UpdateQuotationDto dto, CancellationToken ct);
    Task<QuotationDto> SelectAsync(long id, CancellationToken ct);
    Task<QuotationDto> UnselectAsync(long id, CancellationToken ct);
    Task DeleteAsync(long id, CancellationToken ct);
}