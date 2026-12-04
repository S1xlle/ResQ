using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ResQ.Application.Interfaces;

namespace ResQ.Infrastructure.Notifications;

// Sends emails with the Brevo email API (typed HttpClient).
// The key is in User Secrets (Email:ApiKey). Without a key, the email is saved as an .html file
// in the "outbox" folder instead, so the app still works and you can open what would be sent.
// Failures are logged and never block the user.
public class EmailService : IEmailService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;

    public EmailService(HttpClient http, IConfiguration config, ILogger<EmailService> logger)
    {
        _http = http;
        _config = config;
        _logger = logger;
    }

    public async Task<bool> SendAsync(string toEmail, string toName, string subject, string htmlBody)
    {
        try
        {
            var key = _config["Email:ApiKey"];
            var from = _config["Email:FromAddress"];
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(from))
            {
                await SaveToOutboxAsync(toEmail, subject, htmlBody);
                return true;
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, "v3/smtp/email")
            {
                Content = JsonContent.Create(new
                {
                    sender = new { name = _config["Email:FromName"] ?? "ResQ", email = from },
                    to = new[] { new { email = toEmail, name = toName } },
                    subject,
                    htmlContent = htmlBody
                })
            };
            request.Headers.Add("api-key", key);
            using var response = await _http.SendAsync(request);
            if (response.IsSuccessStatusCode) return true;

            _logger.LogWarning("Email '{Subject}' was not sent: status {Status}.", subject, (int)response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Email '{Subject}' was not sent: {Error}.", subject, ex.GetType().Name);
            return false;
        }
    }

    private async Task SaveToOutboxAsync(string toEmail, string subject, string htmlBody)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "outbox");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid().ToString()[..6]}.html");
        var safeTo = System.Net.WebUtility.HtmlEncode(toEmail);
        var safeSubject = System.Net.WebUtility.HtmlEncode(subject);
        await File.WriteAllTextAsync(file, $"<p><b>To:</b> {safeTo}<br><b>Subject:</b> {safeSubject}</p><hr>{htmlBody}");
        _logger.LogInformation("No email key configured – email '{Subject}' saved to the outbox folder.", subject);
    }
}
