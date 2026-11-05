namespace Elzsi.Api.Configurations;

public class EmailOptions
{
    public string FromAddress { get; set; } = "noreply@elzsi.com";
    public string FromName { get; set; } = "ELZSI System";
    public string SmtpHost { get; set; } = "localhost";
    public int SmtpPort { get; set; } = 25;
    public bool UseSsl { get; set; } = false;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? DevRedirect { get; set; }
}