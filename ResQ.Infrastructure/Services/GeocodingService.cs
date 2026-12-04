using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using ResQ.Application.DTOs.Maps;
using ResQ.Application.Interfaces;

namespace ResQ.Infrastructure.Services;

// OpenStreetMap Nominatim, following its usage policy:
// a generic User-Agent, at most 1 request per second, and results are cached (no repeated calls).
public class GeocodingService : IGeocodingService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTime _lastCall = DateTime.MinValue;

    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly ILogger<GeocodingService> _logger;

    public GeocodingService(HttpClient http, IMemoryCache cache, ILogger<GeocodingService> logger)
    {
        _http = http;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IList<GeocodeResult>> SearchAsync(string address)
    {
        var key = "geo:" + address.Trim().ToLowerInvariant();
        if (_cache.TryGetValue(key, out IList<GeocodeResult>? cached) && cached is not null) return cached;

        var json = await GetAsync($"search?format=jsonv2&limit=5&q={Uri.EscapeDataString(address.Trim())}");
        var list = new List<GeocodeResult>();
        if (json is { ValueKind: JsonValueKind.Array } arr)
            foreach (var item in arr.EnumerateArray())
                if (decimal.TryParse(item.GetProperty("lat").GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) &&
                    decimal.TryParse(item.GetProperty("lon").GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
                    list.Add(new GeocodeResult(item.GetProperty("display_name").GetString() ?? "", Math.Round(lat, 6), Math.Round(lon, 6)));

        // Remember only real answers. If the map service was slow or down (json is null), don't cache the empty list,
        // so the next search asks again instead of showing "No address found" for 24 hours.
        if (json is not null) _cache.Set(key, (IList<GeocodeResult>)list, TimeSpan.FromHours(24));
        return list;
    }

    public async Task<string?> ReverseAsync(decimal latitude, decimal longitude)
    {
        var key = $"rev:{latitude:F5},{longitude:F5}";
        if (_cache.TryGetValue(key, out string? cached)) return cached;

        var json = await GetAsync(string.Format(CultureInfo.InvariantCulture, "reverse?format=jsonv2&lat={0}&lon={1}", latitude, longitude));
        string? name = json is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty("display_name", out var d) ? d.GetString() : null;
        if (json is not null) _cache.Set(key, name, TimeSpan.FromHours(24)); // same rule: never cache a failure
        return name;
    }

    private async Task<JsonElement?> GetAsync(string url)
    {
        await Gate.WaitAsync();
        try
        {
            // 1 request per second.
            var wait = _lastCall.AddSeconds(1) - DateTime.UtcNow;
            if (wait > TimeSpan.Zero) await Task.Delay(wait);
            _lastCall = DateTime.UtcNow;

            using var response = await _http.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Geocoding failed with status {Status}.", (int)response.StatusCode);
                return null;
            }
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return doc.RootElement.Clone();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning("Geocoding error: {Type}.", ex.GetType().Name);
            return null;
        }
        finally
        {
            Gate.Release();
        }
    }
}
