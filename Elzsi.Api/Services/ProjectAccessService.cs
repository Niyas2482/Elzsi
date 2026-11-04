using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class ProjectAccessService : IProjectAccessService
{
    private readonly IProjectRepository _projects;
    private readonly ICurrentUser _user;

    public ProjectAccessService(IProjectRepository projects, ICurrentUser user)
    {
        _projects = projects;
        _user = user;
    }

    // Admin: every project in the company. Anyone else: projects they manage or are an active member of.
    public IQueryable<long> ScopedProjectIds() =>
        _projects.ScopedIds(_user.OrganizationId, _user.UserId, _user.IsAdmin);

    public DataScope Scope() =>
        new(_user.OrganizationId, _user.UserId, _user.IsAdmin, ScopedProjectIds());

    // Not found and not allowed look the same: 404.
    public async Task<Project> GetProjectAsync(long projectId, bool track, CancellationToken ct) =>
        await _projects.GetScopedAsync(projectId, _user.OrganizationId, _user.UserId, _user.IsAdmin, track, ct)
        ?? throw new NotFoundException("Project not found.");
}