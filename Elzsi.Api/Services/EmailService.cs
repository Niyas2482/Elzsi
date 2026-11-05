using System.Net;
using System.Net.Mail;
using Elzsi.Api.Configurations;
using Microsoft.Extensions.Options;

namespace Elzsi.Api.Services;

public interface IEmailService
{
    Task SendAsync(string toAddress, string toName,
        string subject, string htmlBody, CancellationToken ct = default);
}

public class SmtpEmailService : IEmailService
{
    private readonly EmailOptions _opts;
    private readonly ILogger<SmtpEmailService> _log;

    public SmtpEmailService(IOptions<EmailOptions> opts, ILogger<SmtpEmailService> log)
    { _opts = opts.Value; _log = log; }

    public async Task SendAsync(string toAddress, string toName,
        string subject, string htmlBody, CancellationToken ct = default)
    {
        var recipient = _opts.DevRedirect ?? toAddress;

        using var msg = new MailMessage();
        using var smtp = new SmtpClient(_opts.SmtpHost, _opts.SmtpPort);

        msg.From = new MailAddress(_opts.FromAddress, _opts.FromName);
        msg.To.Add(new MailAddress(recipient,
            _opts.DevRedirect != null ? toAddress : toName));
        msg.Subject = subject;
        msg.Body = htmlBody;
        msg.IsBodyHtml = true;

        smtp.EnableSsl = _opts.UseSsl;
        smtp.DeliveryMethod = SmtpDeliveryMethod.Network;
        smtp.UseDefaultCredentials = false;

        if (!string.IsNullOrWhiteSpace(_opts.Username))
            smtp.Credentials = new NetworkCredential(_opts.Username, _opts.Password);

        try
        {
            await smtp.SendMailAsync(msg, ct);
            _log.LogInformation("Email sent to {Recipient} subject={Subject}",
                recipient, subject);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Failed to send email to {Recipient} subject={Subject}",
                recipient, subject);
            throw;
        }
    }
}

// Dev fallback — logs the email body instead of sending it.
public class NoOpEmailService : IEmailService
{
    private readonly ILogger<NoOpEmailService> _log;
    public NoOpEmailService(ILogger<NoOpEmailService> log) => _log = log;

    public Task SendAsync(string toAddress, string toName,
        string subject, string htmlBody, CancellationToken ct = default)
    {
        _log.LogWarning(
            "NoOpEmailService: would have sent '{Subject}' to {To}.\nBody:\n{Body}",
            subject, toAddress, htmlBody);
        return Task.CompletedTask;
    }
}