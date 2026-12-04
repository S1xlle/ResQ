using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ResQ.Infrastructure.Ai;

// Typed HttpClient that talks to the Gemini API.
// The API key comes from User Secrets (Ai:ApiKey) and is sent in a header – never in the URL or logs.
public class GeminiClient
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<GeminiClient> _logger;

    public GeminiClient(HttpClient http, IConfiguration config, ILogger<GeminiClient> logger)
    {
        _http = http;
        _config = config;
        _logger = logger;
    }

    // When the AI fails, we stop calling it for 60 seconds (circuit breaker), so users don't wait.
    private static DateTime _pausedUntil = DateTime.MinValue;

    // Sends the prompt and returns the model's JSON answer, or null if the AI is unavailable.
    public async Task<JsonElement?> AskJsonAsync(string prompt, CancellationToken ct = default)
    {
        if (DateTime.UtcNow < _pausedUntil) return null; // AI recently down -> fallback at once
        var answer = await CallAsync(new object[] { new { text = prompt } }, _config.GetValue("Ai:TimeoutSeconds", 25), ct);
        if (answer is null) _pausedUntil = DateTime.UtcNow.AddSeconds(_config.GetValue("Ai:PauseSecondsAfterFailure", 60));
        return answer;
    }

    // Same, but the AI also looks at a photo ("Snap to report").
    public async Task<JsonElement?> AskJsonWithImageAsync(string prompt, byte[] image, string mimeType, CancellationToken ct = default)
    {
        if (DateTime.UtcNow < _pausedUntil) return null;
        var answer = await CallAsync(new object[] { new { inline_data = new { mime_type = mimeType, data = Convert.ToBase64String(image) } }, new { text = prompt } }, _config.GetValue("Ai:PhotoTimeoutSeconds", 40), ct, tryBackupOnTimeout: true);
        // A photo that fails (blurry, not a real image, too slow) does not pause the AI for everyone else.
        return answer;
    }

    // timeoutSeconds = total limit. tryBackupOnTimeout (photos): if the main model is too slow,
    // give the lighter backup model a chance instead of giving up.
    private async Task<JsonElement?> CallAsync(object[] parts, int timeoutSeconds, CancellationToken outer, bool tryBackupOnTimeout = false)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(outer);
        limit.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        var ct = limit.Token;
        var key = _config["Ai:ApiKey"];
        if (string.IsNullOrWhiteSpace(key))
        {
            _logger.LogWarning("Ai:ApiKey is missing – using the keyword fallback.");
            return null;
        }

        var mainModel = _config["Ai:Model"] ?? "gemini-3.8-flash";
        var backupModel = _config["Ai:BackupModel"] ?? mainModel; // used when the main model is busy
        var body = new
        {
            contents = new[] { new { parts } },
            generationConfig = new { responseMimeType = "application/json", temperature = 0.1 }
        };

        // Try twice (the AI is sometimes busy for a moment).
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var model = attempt == 1 ? mainModel : backupModel;
            // Photos: the main model gets 60% of the time, so the backup still has time to answer.
            using var attemptLimit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (tryBackupOnTimeout && attempt == 1) attemptLimit.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds * 0.6));
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, $"v1beta/models/{model}:generateContent")
                {
                    Content = JsonContent.Create(body)
                };
                request.Headers.Add("x-goog-api-key", key);

                using var response = await _http.SendAsync(request, attemptLimit.Token);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("AI request failed with status {Status} (attempt {Attempt}).", (int)response.StatusCode, attempt);
                    if (((int)response.StatusCode is 429 or >= 500) && attempt == 1) { await Task.Delay(300, ct); continue; }
                    return null;
                }

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                var text = doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
                if (string.IsNullOrWhiteSpace(text)) return null;

                // Remove ```json fences if the model added them.
                text = text.Trim().Trim('`');
                if (text.StartsWith("json", StringComparison.OrdinalIgnoreCase)) text = text[4..];
                return JsonDocument.Parse(text.Trim()).RootElement.Clone();
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
            {
                _logger.LogWarning("AI request error ({Type}) on attempt {Attempt}.", ex.GetType().Name, attempt);
                // A timeout means the AI is too slow right now – don't make the user wait twice.
                if (attempt == 2 || ct.IsCancellationRequested) return null;
                if (ex is TaskCanceledException && !tryBackupOnTimeout) return null;
            }
        }
        return null;
    }
}
