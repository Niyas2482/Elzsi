using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Subcontractors;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class ContractRepository : IContractRepository
{
    private readonly AppDbContext _db;

    public ContractRepository(AppDbContext db) => _db = db;

    // A contract belongs to a project, so the project scope decides what each user sees.
    // For an admin that is every project in the company.
    private IQueryable<SubcontractContract> Scoped(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.SubcontractContracts.Where(c => c.OrganizationId == scope.OrganizationId && ids.Contains(c.ProjectId));
    }

    private static IQueryable<ContractDto> ToDtos(IQueryable<SubcontractContract> query) =>
        query.Select(c => new ContractDto
        {
            Id = c.Id,
            ContractNumber = c.ContractNumber,
            ProjectId = c.ProjectId,
            ProjectCode = c.Project.ProjectCode,
            ProjectName = c.Project.ProjectName,
            ProjectCompleted = c.Project.Status == ProjectStatus.Completed,
            SubcontractorId = c.SubcontractorId,
            SubcontractorName = c.Subcontractor.Name,
            Scope = c.Scope,
            ContractValue = c.ContractValue,
            ApprovedVariations = c.Variations.Where(v => v.Status == VariationStatus.Approved).Sum(v => (decimal?)v.Amount) ?? 0m,
            PendingVariations = c.Variations.Where(v => v.Status == VariationStatus.Pending).Sum(v => (decimal?)v.Amount) ?? 0m,
            RetentionPercent = c.RetentionPercent,
            StartDate = c.StartDate,
            EndDate = c.EndDate,
            CompletionPercent = c.CompletionPercent,
            Status = c.Status,
            CreatedAt = c.CreatedAt,
            RowVersion = c.RowVersion
        });

    // ---------- reads ----------

    public async Task<PagedResult<ContractDto>> SearchAsync(DataScope scope, DateOnly today, ContractListQuery q, CancellationToken ct)
    {
        var query = Scoped(scope).AsNoTracking();

        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(c => c.ProjectId == id); }
        if (q.SubcontractorId.HasValue) { var id = q.SubcontractorId.Value; query = query.Where(c => c.SubcontractorId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(c => c.Status == s); }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(c => c.ContractNumber.Contains(s) || c.Subcontractor.Name.Contains(s) ||
                                     c.Project.ProjectCode.Contains(s) || c.Scope.Contains(s));
        }

        IOrderedQueryable<SubcontractContract> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("number", false) => query.OrderBy(c => c.ContractNumber),
            ("number", true) => query.OrderByDescending(c => c.ContractNumber),
            ("project", false) => query.OrderBy(c => c.Project.ProjectCode),
            ("project", true) => query.OrderByDescending(c => c.Project.ProjectCode),
            ("subcontractor", false) => query.OrderBy(c => c.Subcontractor.Name),
            ("subcontractor", true) => query.OrderByDescending(c => c.Subcontractor.Name),
            ("value", false) => query.OrderBy(c => c.ContractValue),
            ("value", true) => query.OrderByDescending(c => c.ContractValue),
            ("status", false) => query.OrderBy(c => c.Status),
            ("status", true) => query.OrderByDescending(c => c.Status),
            ("enddate", false) => query.OrderBy(c => c.EndDate),
            ("enddate", true) => query.OrderByDescending(c => c.EndDate),
            ("completion", false) => query.OrderBy(c => c.CompletionPercent),
            ("completion", true) => query.OrderByDescending(c => c.CompletionPercent),
            _ => query.OrderByDescending(c => c.CreatedAt)
        };

        return await ToDtos(ordered.ThenBy(c => c.Id)).ToPagedAsync(q, ct);
    }

    public Task<ContractDto?> GetDtoAsync(long id, DataScope scope, DateOnly today, CancellationToken ct) =>
        ToDtos(Scoped(scope).AsNoTracking().Where(c => c.Id == id)).FirstOrDefaultAsync(ct);

    public Task<SubcontractContract?> GetEntityAsync(long id, DataScope scope, CancellationToken ct) =>
        Scoped(scope).FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<List<VariationDto>> VariationsAsync(long contractId, CancellationToken ct) =>
        _db.ContractVariations.AsNoTracking()
            .Where(v => v.ContractId == contractId)
            .OrderByDescending(v => v.VariationNumber)
            .Select(v => new VariationDto
            {
                Id = v.Id,
                VariationNumber = v.VariationNumber,
                Description = v.Description,
                Amount = v.Amount,
                Status = v.Status,
                RequestedByName = _db.Users.Where(u => u.Id == v.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
                CreatedAt = v.CreatedAt,
                DecidedByName = v.DecidedBy == null ? null
                    : _db.Users.Where(u => u.Id == v.DecidedBy).Select(u => u.FullName).FirstOrDefault(),
                DecidedAt = v.DecidedAt,
                DecisionNote = v.DecisionNote,
                RowVersion = v.RowVersion
            })
            .ToListAsync(ct);

    // ---------- variation helpers ----------

    public Task<ContractVariation?> GetVariationAsync(long variationId, long contractId, CancellationToken ct) =>
        _db.ContractVariations.FirstOrDefaultAsync(v => v.Id == variationId && v.ContractId == contractId, ct);

    public async Task<decimal> ApprovedTotalAsync(long contractId, CancellationToken ct) =>
        await _db.ContractVariations
            .Where(v => v.ContractId == contractId && v.Status == VariationStatus.Approved)
            .SumAsync(v => (decimal?)v.Amount, ct) ?? 0m;

    public async Task<int> NextVariationNumberAsync(long contractId, CancellationToken ct) =>
        (await _db.ContractVariations.Where(v => v.ContractId == contractId)
            .MaxAsync(v => (int?)v.VariationNumber, ct) ?? 0) + 1;

    // ---------- checks ----------

    public Task<bool> SubcontractorUsableAsync(long orgId, long subcontractorId, CancellationToken ct) =>
        _db.Subcontractors.AnyAsync(s => s.Id == subcontractorId && s.OrganizationId == orgId && s.IsActive, ct);

    // ---------- writes ----------

    public void Add(SubcontractContract contract) => _db.SubcontractContracts.Add(contract);
    public void AddVariation(ContractVariation variation) => _db.ContractVariations.Add(variation);

    public void SetOriginalRowVersion(SubcontractContract contract, byte[] rowVersion) =>
        _db.Entry(contract).Property(c => c.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}