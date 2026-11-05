using Elzsi.Api.Entities;
using Elzsi.Api.IRepository;

namespace Elzsi.Api.IServices;

public interface IProjectAccessService
{
    IQueryable<long> ScopedProjectIds();
    DataScope Scope();
    Task<Project> GetProjectAsync(long projectId, bool track, CancellationToken ct);
}