using Elzsi.Api.DTOs.Common;

namespace Elzsi.Api.DTOs.Subcontractors;

// Used for both create and update.
public class SaveSubcontractorDto
{
    public string Name { get; set; } = "";
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? GstNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? Address { get; set; }
}

public class SubcontractorDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? GstNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; }
    public int OpenContracts { get; set; }        // Draft and Active contracts
}

public class SubcontractorListQuery : PagedQuery
{
    public bool? IsActive { get; set; }
}