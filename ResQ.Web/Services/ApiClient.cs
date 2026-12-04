using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using ResQ.Application.DTOs.Auth;

namespace ResQ.Web.Services;

// The answer from the API: OK + data, or an error message we can show to the user.
public class ApiResult<T>
{
    public bool Ok { get; init; }
    public int Status { get; init; }
    public T? Data { get; init; }
    public string? Error { get; init; }
}

// Talks to ResQ.API. The JWT is kept inside the encrypted, HttpOnly login cookie (never in JavaScript)
// and is sent with every request. When it expires, the refresh token gets a new one automatically.
public class ApiClient
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly IHttpContextAccessor _context;

    public ApiClient(HttpClient http, IHttpContextAccessor context)
    {
        _http = http;
        _context = context;
    }

    private HttpContext Ctx => _context.HttpContext!;

    public Task<ApiResult<T>> GetAsync<T>(string url) => SendAsync<T>(() => new HttpRequestMessage(HttpMethod.Get, url));
    public Task<ApiResult<T>> PostAsync<T>(string url, object? body) => SendAsync<T>(() => With(HttpMethod.Post, url, body));
    public Task<ApiResult<T>> PutAsync<T>(string url, object? body) => SendAsync<T>(() => With(HttpMethod.Put, url, body));
    public Task<ApiResult<T>> PatchAsync<T>(string url, object? body) => SendAsync<T>(() => With(HttpMethod.Patch, url, body));
    public Task<ApiResult<object>> DeleteAsync(string url) => SendAsync<object>(() => new HttpRequestMessage(HttpMethod.Delete, url));

    // Download a file (CSV report).
    public async Task<ApiResult<byte[]>> GetBytesAsync(string url)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetAccessTokenAsync());
            using var response = await _http.SendAsync(request);
            if (response.IsSuccessStatusCode) return new ApiResult<byte[]> { Ok = true, Status = 200, Data = await response.Content.ReadAsByteArrayAsync() };
            return new ApiResult<byte[]> { Status = (int)response.StatusCode, Error = ErrorText(await response.Content.ReadAsStringAsync(), (int)response.StatusCode) };
        }
        catch (HttpRequestException) { return new ApiResult<byte[]> { Status = 503, Error = "The ResQ API is not running." }; }
    }

    // Upload a file (photo) as multipart/form-data.
    public async Task<ApiResult<T>> PostFileAsync<T>(string url, IFormFile file)
    {
        await using var stream = file.OpenReadStream();
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        var bytes = ms.ToArray();
        return await SendAsync<T>(() =>
        {
            var content = new MultipartFormDataContent();
            var part = new ByteArrayContent(bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(file.ContentType) ? "application/octet-stream" : file.ContentType);
            content.Add(part, "file", Path.GetFileName(file.FileName));
            return new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        });
    }

    // Login without a token (used by the login and register pages).
    public async Task<ApiResult<T>> PostAnonymousAsync<T>(string url, object body)
    {
        try
        {
            using var response = await _http.SendAsync(With(HttpMethod.Post, url, body));
            return await ReadAsync<T>(response);
        }
        catch (HttpRequestException)
        {
            return new ApiResult<T> { Ok = false, Status = 503, Error = "The ResQ API is not running. Start ResQ.API and try again." };
        }
    }

    // The current access token, refreshed if needed (also used by the live notifications).
    public async Task<string?> GetAccessTokenAsync()
    {
        if (Ctx.Items["access_token_override"] is string fresh) return fresh;
        var token = await Ctx.GetTokenAsync("access_token");
        var expires = await Ctx.GetTokenAsync("expires_at");
        if (token is not null && DateTime.TryParse(expires, null, System.Globalization.DateTimeStyles.RoundtripKind, out var exp) && exp > DateTime.UtcNow.AddSeconds(30))
            return token;
        return await RefreshAsync() ? Ctx.Items["access_token_override"] as string : token;
    }

    private static HttpRequestMessage With(HttpMethod method, string url, object? body) =>
        new(method, url) { Content = JsonContent.Create(body ?? new { }, options: Json) };

    private async Task<ApiResult<T>> SendAsync<T>(Func<HttpRequestMessage> make)
    {
        try
        {
            var token = await GetAccessTokenAsync();
            using var request = make();
            if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await _http.SendAsync(request);

            // Token rejected? Refresh once and try again.
            if (response.StatusCode == HttpStatusCode.Unauthorized && await RefreshAsync())
            {
                using var retry = make();
                retry.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetAccessTokenAsync());
                using var second = await _http.SendAsync(retry);
                return await ReadAsync<T>(second);
            }
            return await ReadAsync<T>(response);
        }
        catch (HttpRequestException)
        {
            return new ApiResult<T> { Ok = false, Status = 503, Error = "The ResQ API is not running. Start ResQ.API and try again." };
        }
    }

    private static async Task<ApiResult<T>> ReadAsync<T>(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (response.IsSuccessStatusCode)
        {
            T? data = default;
            if (!string.IsNullOrWhiteSpace(text) && typeof(T) != typeof(object))
                data = JsonSerializer.Deserialize<T>(text, Json);
            return new ApiResult<T> { Ok = true, Status = (int)response.StatusCode, Data = data };
        }
        return new ApiResult<T> { Ok = false, Status = (int)response.StatusCode, Error = ErrorText(text, (int)response.StatusCode) };
    }

    // Turns the API's error JSON into one readable sentence.
    private static string ErrorText(string text, int status)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var parts = new List<string>();
            if (root.TryGetProperty("errors", out var errors))
            {
                if (errors.ValueKind == JsonValueKind.Object)
                    foreach (var p in errors.EnumerateObject())
                        foreach (var e in p.Value.EnumerateArray()) parts.Add(e.GetString() ?? "");
                else if (errors.ValueKind == JsonValueKind.Array)
                    foreach (var e in errors.EnumerateArray()) parts.Add(e.GetString() ?? "");
            }
            if (parts.Count > 0) return string.Join(" ", parts);
            if (root.TryGetProperty("message", out var m)) return m.GetString() ?? "";
        }
        catch (JsonException) { }
        return status switch
        {
            401 => "Please log in again.",
            403 => "You are not allowed to do this.",
            404 => "Not found.",
            _ => "Something went wrong. Please try again."
        };
    }

    private async Task<bool> RefreshAsync()
    {
        var refresh = await Ctx.GetTokenAsync("refresh_token");
        if (refresh is null) return false;

        using var response = await _http.SendAsync(With(HttpMethod.Post, "api/auth/refresh-token", new { refreshToken = refresh }));
        if (!response.IsSuccessStatusCode) return false;
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        if (auth is null) return false;

        // Save the new tokens in the login cookie.
        var result = await Ctx.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (result.Principal is null || result.Properties is null) return false;
        StoreTokens(result.Properties, auth);
        if (!Ctx.Response.HasStarted)
            await Ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, result.Principal, result.Properties);
        // Make the new token visible for the rest of this request.
        Ctx.Items["access_token_override"] = auth.AccessToken;
        return true;
    }

    public static void StoreTokens(AuthenticationProperties props, AuthResponse auth) =>
        props.StoreTokens(new[]
        {
            new AuthenticationToken { Name = "access_token", Value = auth.AccessToken },
            new AuthenticationToken { Name = "refresh_token", Value = auth.RefreshToken },
            new AuthenticationToken { Name = "expires_at", Value = auth.AccessTokenExpiresAt.ToString("o") },
        });
}
