using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.SiteReports;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface ISiteReportRepository
{
    // ---- reads (all scoped to the user's projects) ----
    Task<PagedResult<SiteReportDto>> SearchAsync(DataScope scope, SiteReportListQuery q, CancellationToken ct);
    Task<SiteReportDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<SiteReport?> GetEntityAsync(long id, DataScope scope, CancellationToken ct);
    Task<List<SiteReportEventDto>> EventsAsync(long reportId, CancellationToken ct);

    // ---- checks and helpers ----
    Task<bool> ExistsAsync(long projectId, DateOnly date, long authorId, CancellationToken ct);
    Task<WorkforceSuggestionDto> WorkforceAsync(long orgId, long projectId, DateOnly date, CancellationToken ct);

    // ---- writes ----
    void Add(SiteReport report);
    void Remove(SiteReport report);
    void AddEvent(SiteReportEvent evt);
    void SetOriginalRowVersion(SiteReport report, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}