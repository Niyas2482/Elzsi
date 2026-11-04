using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Projects;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class ProjectService : IProjectService
{
    private readonly IProjectRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;

    public ProjectService(IProjectRepository repo, ICurrentUser user, IProjectAccessService access, IAuditService audit)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
    }

    // ---------- read ----------

    public Task<PagedResult<ProjectDto>> ListAsync(ProjectListQuery q, CancellationToken ct) =>
        _repo.SearchAsync(_user.OrganizationId, _user.UserId, _user.IsAdmin, q, ct);

    public async Task<ProjectDto> GetAsync(long id, CancellationToken ct) =>
        await _repo.GetDtoAsync(id, _user.OrganizationId, _user.UserId, _user.IsAdmin, ct)
        ?? throw new NotFoundException("Project not found.");

    // ---------- create / update ----------

    public async Task<ProjectDto> CreateAsync(CreateProjectDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        await ValidateClientAndManagerAsync(dto.ClientId, dto.ManagerId, ct);

        var code = dto.ProjectCode.Trim().ToUpperInvariant();
        if (await _repo.CodeExistsAsync(orgId, code, ct))
            throw new ConflictException($"Project code '{code}' already exists.");

        var project = new Project
        {
            OrganizationId = orgId,
            ProjectCode = code,
            ProjectName = dto.ProjectName.Trim(),
            ClientId = dto.ClientId,
            SiteAddress = dto.SiteAddress.Trim(),
            City = dto.City.Trim(),
            Category = ProjectCategories.Normalize(dto.Category)!,
            ManagerId = dto.ManagerId,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            ApprovedBudget = dto.ApprovedBudget,
            Description = dto.Description.ToNullIfBlank(),
            Status = ProjectStatus.Planning,
            CreatedBy = _user.UserId
        };

        // The manager is also added as a member, so scope checks stay simple.
        project.Members.Add(new ProjectMember { OrganizationId = orgId, UserId = dto.ManagerId });

        _repo.Add(project);
        await _repo.SaveAsync(ct);   // the unique index on (OrganizationId, ProjectCode) is the final guard

        _audit.Record("ProjectCreated", "Project", project.Id, null, Snapshot(project));
        await _repo.SaveAsync(ct);

        return await GetAsync(project.Id, ct);
    }

    public async Task<ProjectDto> UpdateAsync(long id, UpdateProjectDto dto, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(id, track: true, ct);

        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("A completed project cannot be edited.");

        await ValidateClientAndManagerAsync(dto.ClientId, dto.ManagerId, ct);

        var old = Snapshot(project);

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(project, dto.RowVersion);

        project.ProjectName = dto.ProjectName.Trim();
        project.ClientId = dto.ClientId;
        project.SiteAddress = dto.SiteAddress.Trim();
        project.City = dto.City.Trim();
        project.Category = ProjectCategories.Normalize(dto.Category)!;
        project.ManagerId = dto.ManagerId;
        project.StartDate = dto.StartDate;
        project.EndDate = dto.EndDate;
        project.ApprovedBudget = dto.ApprovedBudget;
        project.Description = dto.Description.ToNullIfBlank();
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _user.UserId;

        // A new manager must also be a member.
        var membership = await _repo.GetMemberAsync(id, dto.ManagerId, activeOnly: false, ct);
        if (membership is null)
            _repo.AddMember(new ProjectMember { OrganizationId = project.OrganizationId, ProjectId = id, UserId = dto.ManagerId });
        else
            membership.IsActive = true;

        _audit.Record("ProjectUpdated", "Project", id, old, Snapshot(project));
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task<ProjectDto> ChangeStatusAsync(long id, ChangeStatusDto dto, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(id, track: true, ct);

        if (project.Status == dto.Status)
            throw new BusinessRuleException($"The project is already {project.Status}.");

        if (!ProjectStatusRules.CanChange(project.Status, dto.Status))
            throw new BusinessRuleException($"A project cannot change from {project.Status} to {dto.Status}.");

        var oldStatus = project.Status;
        project.Status = dto.Status;
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _user.UserId;

        _audit.Record("ProjectStatusChanged", "Project", id,
            new { Status = oldStatus.ToString() }, new { Status = dto.Status.ToString() });
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    // ---------- members ----------

    public async Task<List<ProjectMemberDto>> ListMembersAsync(long id, CancellationToken ct)
    {
        await _access.GetProjectAsync(id, track: false, ct);   // 404 if not allowed
        return await _repo.MembersAsync(id, ct);
    }

    public async Task AddMemberAsync(long id, AddProjectMemberDto dto, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(id, track: false, ct);

        if (!await _repo.UserIsActiveAsync(_user.OrganizationId, dto.UserId, ct))
            throw new BusinessRuleException("The selected user does not exist or is inactive.");

        var member = await _repo.GetMemberAsync(id, dto.UserId, activeOnly: false, ct);

        if (member is { IsActive: true })
            throw new ConflictException("This user is already a member of the project.");

        if (member is null)
            _repo.AddMember(new ProjectMember { OrganizationId = project.OrganizationId, ProjectId = id, UserId = dto.UserId });
        else
            member.IsActive = true;

        _audit.Record("ProjectMemberAdded", "Project", id, null, new { dto.UserId });
        await _repo.SaveAsync(ct);
    }

    public async Task RemoveMemberAsync(long id, long userId, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(id, track: false, ct);

        if (project.ManagerId == userId)
            throw new BusinessRuleException("This user is the project manager. Assign a different manager first.");

        var member = await _repo.GetMemberAsync(id, userId, activeOnly: true, ct)
                     ?? throw new NotFoundException("Member not found.");

        member.IsActive = false;   // history is kept, nothing is deleted
        _audit.Record("ProjectMemberRemoved", "Project", id, new { UserId = userId });
        await _repo.SaveAsync(ct);
    }

    // ---------- helpers ----------

    private async Task ValidateClientAndManagerAsync(long clientId, long managerId, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;

        if (!await _repo.ClientIsActiveAsync(orgId, clientId, ct))
            throw new BusinessRuleException("The selected client does not exist or is inactive.");

        var allowedRoles = new[] { Roles.Manager, Roles.ProjectManager };
        if (!await _repo.UserHasAnyRoleAsync(orgId, managerId, allowedRoles, ct))
            throw new BusinessRuleException("The selected manager does not exist, is inactive, or does not hold the Manager role.");
    }

    private static object Snapshot(Project p) => new
    {
        p.ProjectCode,
        p.ProjectName,
        p.ClientId,
        p.ManagerId,
        p.City,
        p.Category,
        StartDate = p.StartDate.ToString("yyyy-MM-dd"),
        EndDate = p.EndDate.ToString("yyyy-MM-dd"),
        p.ApprovedBudget,
        Status = p.Status.ToString()
    };
}