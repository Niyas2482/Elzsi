
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Elzsi.Api.Configurations;
using Microsoft.Extensions.Options;

namespace Elzsi.Api.Services;

public interface IEmailService
{
    Task SendAsync(
        string toAddress,
        string toName,
        string subject,
        string htmlBody,
        CancellationToken ct = default);
}

public class BrevoEmailService : IEmailService
{
    private readonly HttpClient _httpClient;
    private readonly EmailOptions _opts;
    private readonly ILogger<BrevoEmailService> _log;

    public BrevoEmailService(
        HttpClient httpClient,
        IOptions<EmailOptions> opts,
        ILogger<BrevoEmailService> log)
    {
        _httpClient = httpClient;
        _opts = opts.Value;
        _log = log;
    }

    public async Task SendAsync(
        string toAddress,
        string toName,
        string subject,
        string htmlBody,
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "v3/smtp/email");

        request.Headers.TryAddWithoutValidation(
            "api-key",
            _opts.ApiKey);

        request.Headers.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));

        request.Content = JsonContent.Create(new
        {
            sender = new
            {
                email = _opts.FromAddress,
                name = _opts.FromName
            },
            to = new[]
            {
                new
                {
                    email = toAddress,
                    name = toName
                }
            },
            subject,
            htmlContent = htmlBody
        });

        try
        {
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Brevo email delivery failed with status {(int)response.StatusCode}.",
                    null,
                    response.StatusCode);
            }

            _log.LogInformation("Email accepted by Brevo.");
        }
        catch (HttpRequestException ex)
        {
            _log.LogError(
                ex,
                "Brevo API request failed. Status={StatusCode}",
                (int?)ex.StatusCode);

            throw;
        }
    }
}

// Development fallback — does not send real emails.
public class NoOpEmailService : IEmailService
{
    private readonly ILogger<NoOpEmailService> _log;

    public NoOpEmailService(ILogger<NoOpEmailService> log)
    {
        _log = log;
    }

    public Task SendAsync(
        string toAddress,
        string toName,
        string subject,
        string htmlBody,
        CancellationToken ct = default)
    {
        _log.LogDebug(
            "Email delivery skipped by NoOpEmailService in Development.");

        return Task.CompletedTask;
    }
}
