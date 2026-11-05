using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Workers;

public abstract class WorkerBodyDto
{
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public long TradeId { get; set; }
    public WageType WageType { get; set; }
    public decimal WageRate { get; set; }
    public DateOnly JoiningDate { get; set; }
}

public class CreateWorkerDto : WorkerBodyDto
{
    // Required for managers. Optional for admins (they can assign later).
    public long? ProjectId { get; set; }
}

public class UpdateWorkerDto : WorkerBodyDto
{
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ChangeWorkerStatusDto
{
    public WorkerStatus Status { get; set; }
    public DateOnly? LeavingDate { get; set; }
}

public class AddAssignmentDto
{
    public long ProjectId { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
}

public class EndAssignmentDto
{
    public DateOnly ToDate { get; set; }
}

public class WorkerProjectDto
{
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
}

public class WorkerDto
{
    public long Id { get; set; }
    public string WorkerCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public long TradeId { get; set; }
    public string TradeName { get; set; } = "";
    public WageType WageType { get; set; }
    public decimal WageRate { get; set; }
    public DateOnly JoiningDate { get; set; }
    public DateOnly? LeavingDate { get; set; }
    public WorkerStatus Status { get; set; }
    public List<WorkerProjectDto> CurrentProjects { get; set; } = new();
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class AssignmentDto
{
    public long Id { get; set; }
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public DateOnly FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public bool IsCurrent { get; set; }
}

public class WorkerListQuery : PagedQuery
{
    public long? TradeId { get; set; }
    public WorkerStatus? Status { get; set; }
    public long? ProjectId { get; set; }
}