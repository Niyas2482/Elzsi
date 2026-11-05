using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.SiteReports;

namespace Elzsi.Api.IServices;

public interface ISiteReportService
{
    Task<PagedResult<SiteReportDto>> ListAsync(SiteReportListQuery q, CancellationToken ct);
    Task<SiteReportDto> GetAsync(long id, CancellationToken ct);
    Task<List<SiteReportEventDto>> EventsAsync(long id, CancellationToken ct);
    Task<WorkforceSuggestionDto> WorkforceSuggestionAsync(WorkforceSuggestionQuery q, CancellationToken ct);
    Task<SiteReportDto> CreateAsync(CreateSiteReportDto dto, CancellationToken ct);
    Task<SiteReportDto> UpdateAsync(long id, UpdateSiteReportDto dto, CancellationToken ct);
    Task<SiteReportDto> SubmitAsync(long id, CancellationToken ct);
    Task<SiteReportDto> ReviewAsync(long id, ReviewSiteReportDto dto, CancellationToken ct);
    Task<SiteReportDto> ReturnAsync(long id, ReturnSiteReportDto dto, CancellationToken ct);
    Task DiscardAsync(long id, CancellationToken ct);
}