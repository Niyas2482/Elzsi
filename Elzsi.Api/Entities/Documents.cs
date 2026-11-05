namespace Elzsi.Api.Entities;

// A document is a named attachment on any record.
// Each time a new file is uploaded for the same document, a new version is added.
// Only the latest version is shown by default.
public class ProjectDocument
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    // What is this document attached to?
    public string EntityType { get; set; } = "";   // e.g. "Project", "Expense", "PurchaseOrder"
    public long EntityId { get; set; }

    public string Title { get; set; } = "";   // "Foundation drawings Rev 2"
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public List<DocumentVersion> Versions { get; set; } = new();
}

// One row per uploaded file. The latest version is the one with the highest VersionNumber.
public class DocumentVersion
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }

    public long DocumentId { get; set; }
    public ProjectDocument Document { get; set; } = null!;

    public int VersionNumber { get; set; }   // 1, 2, 3 …
    public string FileName { get; set; } = "";   // original file name
    public string StoredPath { get; set; } = "";   // path relative to RootPath
    public string ContentType { get; set; } = "";
    public long FileSizeBytes { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public long UploadedBy { get; set; }
}