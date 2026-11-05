using Elzsi.Api.DTOs.Documents;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Elzsi.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/documents")]
[Authorize]
public class DocumentsController : ControllerBase
{
    private readonly IDocumentRepository _repo;
    private readonly IFileStorageService _storage;
    private readonly ICurrentUser _user;

    public DocumentsController(IDocumentRepository repo, IFileStorageService storage, ICurrentUser user)
    { _repo = repo; _storage = storage; _user = user; }

    // List all documents for a given entity (e.g. all docs on project 7)
    [HttpGet]
    public async Task<ActionResult<List<DocumentDto>>> List([FromQuery] DocumentListQuery q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q.EntityType) || q.EntityId < 1)
            return BadRequest("EntityType and EntityId are required.");
        return Ok(await _repo.ListAsync(_user.OrganizationId, q.EntityType, q.EntityId, ct));
    }

    // Get one document with all its versions
    [HttpGet("{id:long}")]
    public async Task<ActionResult<DocumentDto>> Get(long id, CancellationToken ct)
    {
        var dto = await _repo.GetDtoAsync(id, _user.OrganizationId, ct)
            ?? throw new NotFoundException("Document not found.");
        return Ok(dto);
    }

    // Upload a new document (first version)
    [HttpPost]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<ActionResult<DocumentDto>> Upload([FromForm] UploadDocumentDto dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.Title)) return BadRequest("Title is required.");
        if (string.IsNullOrWhiteSpace(dto.EntityType) || dto.EntityId < 1) return BadRequest("EntityType and EntityId are required.");
        _storage.ValidateFile(dto.File);

        var orgId = _user.OrganizationId;
        var subDir = Path.Combine(orgId.ToString(), dto.EntityType, dto.EntityId.ToString());
        var (path, ct2) = await _storage.SaveAsync(dto.File, subDir, ct);

        var doc = new ProjectDocument
        {
            OrganizationId = orgId,
            EntityType = dto.EntityType.Trim(),
            EntityId = dto.EntityId,
            Title = dto.Title.Trim(),
            Description = dto.Description?.Trim(),
            CreatedBy = _user.UserId,
        };
        doc.Versions.Add(new DocumentVersion
        {
            OrganizationId = orgId,
            VersionNumber = 1,
            FileName = dto.File.FileName,
            StoredPath = path,
            ContentType = ct2,
            FileSizeBytes = dto.File.Length,
            UploadedBy = _user.UserId,
        });

        _repo.Add(doc);
        await _repo.SaveAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = doc.Id }, await _repo.GetDtoAsync(doc.Id, orgId, ct));
    }

    // Update title / description only
    [HttpPut("{id:long}")]
    public async Task<ActionResult<DocumentDto>> Update(long id, [FromBody] UpdateDocumentDto dto, CancellationToken ct)
    {
        var doc = await _repo.GetAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Document not found.");
        if (string.IsNullOrWhiteSpace(dto.Title)) return BadRequest("Title is required.");
        doc.Title = dto.Title.Trim(); doc.Description = dto.Description?.Trim();
        doc.UpdatedAt = DateTime.UtcNow; doc.UpdatedBy = _user.UserId;
        await _repo.SaveAsync(ct);
        return Ok(await _repo.GetDtoAsync(id, _user.OrganizationId, ct));
    }

    // Upload a new version of an existing document
    [HttpPost("{id:long}/versions")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<ActionResult<DocumentDto>> AddVersion(long id, [FromForm] AddVersionDto dto, CancellationToken ct)
    {
        var doc = await _repo.GetAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Document not found.");
        _storage.ValidateFile(dto.File);

        var nextVer = (doc.Versions.Max(v => (int?)v.VersionNumber) ?? 0) + 1;
        var subDir = Path.Combine(_user.OrganizationId.ToString(), doc.EntityType, doc.EntityId.ToString());
        var (path, ct2) = await _storage.SaveAsync(dto.File, subDir, ct);

        doc.Versions.Add(new DocumentVersion
        {
            OrganizationId = _user.OrganizationId,
            VersionNumber = nextVer,
            FileName = dto.File.FileName,
            StoredPath = path,
            ContentType = ct2,
            FileSizeBytes = dto.File.Length,
            UploadedBy = _user.UserId,
        });
        doc.UpdatedAt = DateTime.UtcNow; doc.UpdatedBy = _user.UserId;
        await _repo.SaveAsync(ct);
        return Ok(await _repo.GetDtoAsync(id, _user.OrganizationId, ct));
    }

    // Download a specific version
    [HttpGet("{id:long}/versions/{versionId:long}/download")]
    public async Task<IActionResult> Download(long id, long versionId, CancellationToken ct)
    {
        var doc = await _repo.GetAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Document not found.");
        var ver = doc.Versions.FirstOrDefault(v => v.Id == versionId) ?? throw new NotFoundException("Version not found.");
        var (stream, contentType, fileName) = _storage.OpenRead(ver.StoredPath, ver.FileName);
        return File(stream, contentType, fileName);
    }

    // Delete a whole document (all versions, all files on disk)
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var doc = await _repo.GetAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Document not found.");
        foreach (var v in doc.Versions) await _storage.DeleteAsync(v.StoredPath);
        _repo.Remove(doc);
        await _repo.SaveAsync(ct);
        return NoContent();
    }
}