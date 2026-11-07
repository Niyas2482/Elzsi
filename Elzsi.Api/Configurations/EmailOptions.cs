
namespace Elzsi.Api.Configurations;

public class EmailOptions
{
    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "ELZSI System";

    public string? ApiKey { get; set; }
}
