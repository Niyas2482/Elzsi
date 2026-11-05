using Microsoft.AspNetCore.Http;

namespace Elzsi.Api.DTOs.Documents;

public class UploadDocumentDto
{
    public string EntityType { get; set; } = "";
    public long EntityId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public IFormFile File { get; set; } = null!;
}

public class AddVersionDto
{
    public IFormFile File { get; set; } = null!;
}

public class UpdateDocumentDto
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
}

public class DocumentVersionDto
{
    public long Id { get; set; }
    public int VersionNumber { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long FileSizeBytes { get; set; }
    public string UploadedByName { get; set; } = "";
    public DateTime UploadedAt { get; set; }
    public string DownloadUrl { get; set; } = "";
}

public class DocumentDto
{
    public long Id { get; set; }
    public string EntityType { get; set; } = "";
    public long EntityId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string CreatedByName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public int VersionCount { get; set; }
    public DocumentVersionDto? LatestVersion { get; set; }
    public List<DocumentVersionDto> AllVersions { get; set; } = new();
}

public class DocumentListQuery
{
    public string EntityType { get; set; } = "";
    public long EntityId { get; set; }
}