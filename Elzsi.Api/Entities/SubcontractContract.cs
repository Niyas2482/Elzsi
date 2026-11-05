namespace Elzsi.Api.Entities;

public enum ContractStatus : byte { Draft = 0, Active = 1, Completed = 2, Terminated = 3 }

public enum VariationStatus : byte { Pending = 0, Approved = 1, Rejected = 2 }

public class SubcontractContract
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public long SubcontractorId { get; set; }
    public Subcontractor Subcontractor { get; set; } = null!;

    public string ContractNumber { get; set; } = "";     // generated, e.g. SC-000001
    public string Scope { get; set; } = "";
    public decimal ContractValue { get; set; }           // the ORIGINAL value. It is never edited once Active.
    public decimal RetentionPercent { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal CompletionPercent { get; set; }
    public ContractStatus Status { get; set; } = ContractStatus.Draft;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public List<ContractVariation> Variations { get; set; } = new();
}

// Only ever added and decided. Never edited, never deleted.
public class ContractVariation
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public long ContractId { get; set; }
    public SubcontractContract Contract { get; set; } = null!;

    public int VariationNumber { get; set; }             // 1, 2, 3 ... within the contract
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }                  // positive adds to the value, negative reduces it
    public VariationStatus Status { get; set; } = VariationStatus.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }                  // who proposed it

    public long? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}