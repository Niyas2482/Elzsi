using Elzsi.Api.DTOs.Common;

namespace Elzsi.Api.DTOs.Clients;

// Used for both create and update.
public class SaveClientDto
{
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? GstNumber { get; set; }
}

public class ClientDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? GstNumber { get; set; }
    public bool IsActive { get; set; }
}

public class ClientListQuery : PagedQuery
{
    public bool? IsActive { get; set; }
}