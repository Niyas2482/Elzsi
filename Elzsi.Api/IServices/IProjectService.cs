using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Projects;

namespace Elzsi.Api.IServices;

public interface IProjectService
{
    Task<PagedResult<ProjectDto>> ListAsync(ProjectListQuery q, CancellationToken ct);
    Task<ProjectDto> GetAsync(long id, CancellationToken ct);
    Task<ProjectDto> CreateAsync(CreateProjectDto dto, CancellationToken ct);
    Task<ProjectDto> UpdateAsync(long id, UpdateProjectDto dto, CancellationToken ct);
    Task<ProjectDto> ChangeStatusAsync(long id, ChangeStatusDto dto, CancellationToken ct);
    Task<List<ProjectMemberDto>> ListMembersAsync(long id, CancellationToken ct);
    Task AddMemberAsync(long id, AddProjectMemberDto dto, CancellationToken ct);
    Task RemoveMemberAsync(long id, long userId, CancellationToken ct);
}