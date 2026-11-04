using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Subcontractors;

public abstract class ContractBodyDto
{
    public string Scope { get; set; } = "";
    public decimal ContractValue { get; set; }
    public decimal RetentionPercent { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

public class CreateContractDto : ContractBodyDto
{
    public long ProjectId { get; set; }
    public long SubcontractorId { get; set; }
}

public class UpdateContractDto : ContractBodyDto
{
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ChangeContractStatusDto
{
    public ContractStatus Status { get; set; }
}

public class UpdateCompletionDto
{
    public decimal CompletionPercent { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ProposeVariationDto
{
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
}

public class ApproveVariationDto
{
    public string? Note { get; set; }
}

public class RejectVariationDto
{
    public string Note { get; set; } = "";
}

public class ContractDto
{
    public long Id { get; set; }
    public string ContractNumber { get; set; } = "";
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public bool ProjectCompleted { get; set; }
    public long SubcontractorId { get; set; }
    public string SubcontractorName { get; set; } = "";
    public string Scope { get; set; } = "";

    public decimal ContractValue { get; set; }          // original
    public decimal ApprovedVariations { get; set; }
    public decimal PendingVariations { get; set; }
    public decimal CurrentValue { get; set; }           // original + approved variations

    public decimal RetentionPercent { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal CompletionPercent { get; set; }
    public ContractStatus Status { get; set; }
    public bool IsOverdue { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    // Worked out by the server for the current user, so the screens never guess.
    public bool CanEdit { get; set; }
    public bool CanUpdateProgress { get; set; }
    public bool CanProposeVariation { get; set; }
    public List<ContractStatus> AllowedNext { get; set; } = new();
}

public class VariationDto
{
    public long Id { get; set; }
    public int VariationNumber { get; set; }
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public VariationStatus Status { get; set; }
    public string? RequestedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? DecidedByName { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
    public bool CanDecide { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ContractListQuery : PagedQuery
{
    public long? ProjectId { get; set; }
    public long? SubcontractorId { get; set; }
    public ContractStatus? Status { get; set; }
}