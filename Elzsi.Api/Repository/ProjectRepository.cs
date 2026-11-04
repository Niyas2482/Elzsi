using System.Linq.Expressions;
using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Projects;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class ProjectRepository : IProjectRepository
{
    private readonly AppDbContext _db;

    public ProjectRepository(AppDbContext db) => _db = db;

    private static readonly Expression<Func<Project, ProjectDto>> ToDto = p => new ProjectDto
    {
        Id = p.Id,
        ProjectCode = p.ProjectCode,
        ProjectName = p.ProjectName,
        ClientId = p.ClientId,
        ClientName = p.Client.Name,
        SiteAddress = p.SiteAddress,
        City = p.City,
        Category = p.Category,
        ManagerId = p.ManagerId,
        ManagerName = p.Manager.FullName,
        StartDate = p.StartDate,
        EndDate = p.EndDate,
        ApprovedBudget = p.ApprovedBudget,
        Status = p.Status,
        Description = p.Description,
        CreatedAt = p.CreatedAt,
        RowVersion = p.RowVersion
    };

    // Admin: every project in the company. Anyone else: projects they manage or are an active member of.
    private IQueryable<Project> Scoped(long orgId, long userId, bool isAdmin)
    {
        var query = _db.Projects.Where(p => p.OrganizationId == orgId);
        return isAdmin
            ? query
            : query.Where(p => p.ManagerId == userId || p.Members.Any(m => m.UserId == userId && m.IsActive));
    }

    public IQueryable<long> ScopedIds(long orgId, long userId, bool isAdmin) =>
        Scoped(orgId, userId, isAdmin).Select(p => p.Id);

    public Task<Project?> GetScopedAsync(long id, long orgId, long userId, bool isAdmin, bool track, CancellationToken ct)
    {
        var query = Scoped(orgId, userId, isAdmin);
        if (!track) query = query.AsNoTracking();
        return query.FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    // ---------- reads ----------

    public async Task<PagedResult<ProjectDto>> SearchAsync(long orgId, long userId, bool isAdmin, ProjectListQuery q, CancellationToken ct)
    {
        var query = Scoped(orgId, userId, isAdmin).AsNoTracking().Where(p => p.IsActive);

        if (q.Status.HasValue) query = query.Where(p => p.Status == q.Status.Value);
        if (q.ClientId.HasValue) query = query.Where(p => p.ClientId == q.ClientId.Value);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(p => p.ProjectCode.Contains(s) || p.ProjectName.Contains(s) || p.City.Contains(s));
        }

        IOrderedQueryable<Project> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("code", false) => query.OrderBy(p => p.ProjectCode),
            ("code", true) => query.OrderByDescending(p => p.ProjectCode),
            ("name", false) => query.OrderBy(p => p.ProjectName),
            ("name", true) => query.OrderByDescending(p => p.ProjectName),
            ("startdate", false) => query.OrderBy(p => p.StartDate),
            ("startdate", true) => query.OrderByDescending(p => p.StartDate),
            ("enddate", false) => query.OrderBy(p => p.EndDate),
            ("enddate", true) => query.OrderByDescending(p => p.EndDate),
            ("budget", false) => query.OrderBy(p => p.ApprovedBudget),
            ("budget", true) => query.OrderByDescending(p => p.ApprovedBudget),
            ("status", false) => query.OrderBy(p => p.Status),
            ("status", true) => query.OrderByDescending(p => p.Status),
            _ => query.OrderByDescending(p => p.CreatedAt)
        };

        return await ordered.ThenBy(p => p.Id).Select(ToDto).ToPagedAsync(q, ct);
    }

    public Task<ProjectDto?> GetDtoAsync(long id, long orgId, long userId, bool isAdmin, CancellationToken ct) =>
        Scoped(orgId, userId, isAdmin).AsNoTracking().Where(p => p.Id == id).Select(ToDto).FirstOrDefaultAsync(ct);

    public Task<List<ProjectMemberDto>> MembersAsync(long projectId, CancellationToken ct) =>
        _db.ProjectMembers.AsNoTracking()
            .Where(m => m.ProjectId == projectId && m.IsActive)
            .OrderBy(m => m.User.FullName)
            .Select(m => new ProjectMemberDto
            {
                UserId = m.UserId,
                FullName = m.User.FullName,
                Email = m.User.Email,
                IsManager = m.UserId == m.Project.ManagerId,
                AssignedAt = m.AssignedAt
            })
            .ToListAsync(ct);

    public Task<ProjectMember?> GetMemberAsync(long projectId, long userId, bool activeOnly, CancellationToken ct) =>
        _db.ProjectMembers.FirstOrDefaultAsync(
            m => m.ProjectId == projectId && m.UserId == userId && (!activeOnly || m.IsActive), ct);

    // ---------- checks ----------

    public Task<bool> CodeExistsAsync(long orgId, string code, CancellationToken ct) =>
        _db.Projects.AnyAsync(p => p.OrganizationId == orgId && p.ProjectCode == code, ct);

    public Task<bool> ClientIsActiveAsync(long orgId, long clientId, CancellationToken ct) =>
        _db.Clients.AnyAsync(c => c.Id == clientId && c.OrganizationId == orgId && c.IsActive, ct);

    public Task<bool> UserHasAnyRoleAsync(long orgId, long userId, string[] roles, CancellationToken ct) =>
        _db.Users.AnyAsync(u => u.Id == userId && u.OrganizationId == orgId && u.IsActive &&
                                u.UserRoles.Any(ur => roles.Contains(ur.Role.Name)), ct);

    public Task<bool> UserIsActiveAsync(long orgId, long userId, CancellationToken ct) =>
        _db.Users.AnyAsync(u => u.Id == userId && u.OrganizationId == orgId && u.IsActive, ct);

    // ---------- writes ----------

    public void Add(Project project) => _db.Projects.Add(project);
    public void AddMember(ProjectMember member) => _db.ProjectMembers.Add(member);

    public void SetOriginalRowVersion(Project project, byte[] rowVersion) =>
        _db.Entry(project).Property(p => p.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}