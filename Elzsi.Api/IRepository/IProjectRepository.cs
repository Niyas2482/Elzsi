using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Projects;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IProjectRepository
{
    // ---- scope ----
    IQueryable<long> ScopedIds(long orgId, long userId, bool isAdmin);
    Task<Project?> GetScopedAsync(long id, long orgId, long userId, bool isAdmin, bool track, CancellationToken ct);

    // ---- reads ----
    Task<PagedResult<ProjectDto>> SearchAsync(long orgId, long userId, bool isAdmin, ProjectListQuery q, CancellationToken ct);
    Task<ProjectDto?> GetDtoAsync(long id, long orgId, long userId, bool isAdmin, CancellationToken ct);
    Task<List<ProjectMemberDto>> MembersAsync(long projectId, CancellationToken ct);
    Task<ProjectMember?> GetMemberAsync(long projectId, long userId, bool activeOnly, CancellationToken ct);

    // ---- checks ----
    Task<bool> CodeExistsAsync(long orgId, string code, CancellationToken ct);
    Task<bool> ClientIsActiveAsync(long orgId, long clientId, CancellationToken ct);
    Task<bool> UserHasAnyRoleAsync(long orgId, long userId, string[] roles, CancellationToken ct);
    Task<bool> UserIsActiveAsync(long orgId, long userId, CancellationToken ct);

    // ---- writes ----
    void Add(Project project);
    void AddMember(ProjectMember member);
    void SetOriginalRowVersion(Project project, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}