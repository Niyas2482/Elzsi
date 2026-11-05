using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Documents;
using Elzsi.Api.Entities;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.IRepository;

public interface IDocumentRepository
{
    Task<List<DocumentDto>> ListAsync(long orgId, string entityType, long entityId, CancellationToken ct);
    Task<ProjectDocument?> GetAsync(long id, long orgId, CancellationToken ct);
    Task<DocumentDto?> GetDtoAsync(long id, long orgId, CancellationToken ct);
    void Add(ProjectDocument doc);
    void Remove(ProjectDocument doc);
    void RemoveVersion(DocumentVersion v);
    Task SaveAsync(CancellationToken ct);
}