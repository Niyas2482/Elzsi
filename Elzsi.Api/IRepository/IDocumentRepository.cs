namespace Elzsi.Api.Repository;

using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Documents;
using Elzsi.Api.Entities;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

public class DocumentRepository : IDocumentRepository
{
    private readonly AppDbContext _db;
    public DocumentRepository(AppDbContext db) => _db = db;

    private IQueryable<DocumentDto> ToDtos(IQueryable<ProjectDocument> q, bool includeAllVersions = false) =>
        q.Select(d => new DocumentDto
        {
            Id = d.Id,
            EntityType = d.EntityType,
            EntityId = d.EntityId,
            Title = d.Title,
            Description = d.Description,
            CreatedByName = _db.Users.Where(u => u.Id == d.CreatedBy).Select(u => u.FullName).FirstOrDefault() ?? "",
            CreatedAt = d.CreatedAt,
            VersionCount = d.Versions.Count,
            LatestVersion = d.Versions
                .OrderByDescending(v => v.VersionNumber)
                .Select(v => new DocumentVersionDto
                {
                    Id = v.Id,
                    VersionNumber = v.VersionNumber,
                    FileName = v.FileName,
                    ContentType = v.ContentType,
                    FileSizeBytes = v.FileSizeBytes,
                    UploadedByName = _db.Users.Where(u => u.Id == v.UploadedBy).Select(u => u.FullName).FirstOrDefault() ?? "",
                    UploadedAt = v.UploadedAt,
                    DownloadUrl = $"/api/documents/{d.Id}/versions/{v.Id}/download"
                })
                .FirstOrDefault(),
        });

    public Task<List<DocumentDto>> ListAsync(long orgId, string entityType, long entityId, CancellationToken ct) =>
        ToDtos(_db.Documents.AsNoTracking()
            .Where(d => d.OrganizationId == orgId && d.EntityType == entityType && d.EntityId == entityId)
            .OrderBy(d => d.CreatedAt))
        .ToListAsync(ct);

    public Task<ProjectDocument?> GetAsync(long id, long orgId, CancellationToken ct) =>
        _db.Documents.Include(d => d.Versions)
            .FirstOrDefaultAsync(d => d.Id == id && d.OrganizationId == orgId, ct);

    public async Task<DocumentDto?> GetDtoAsync(long id, long orgId, CancellationToken ct)
    {
        var dto = await ToDtos(_db.Documents.AsNoTracking().Where(d => d.Id == id && d.OrganizationId == orgId)).FirstOrDefaultAsync(ct);
        if (dto is null) return null;
        dto.AllVersions = await _db.DocumentVersions.AsNoTracking()
            .Where(v => v.DocumentId == id)
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new DocumentVersionDto
            {
                Id = v.Id,
                VersionNumber = v.VersionNumber,
                FileName = v.FileName,
                ContentType = v.ContentType,
                FileSizeBytes = v.FileSizeBytes,
                UploadedByName = _db.Users.Where(u => u.Id == v.UploadedBy).Select(u => u.FullName).FirstOrDefault() ?? "",
                UploadedAt = v.UploadedAt,
                DownloadUrl = $"/api/documents/{id}/versions/{v.Id}/download"
            }).ToListAsync(ct);
        return dto;
    }

    public void Add(ProjectDocument doc) => _db.Documents.Add(doc);
    public void Remove(ProjectDocument doc) => _db.Documents.Remove(doc);
    public void RemoveVersion(DocumentVersion v) => _db.DocumentVersions.Remove(v);
    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}