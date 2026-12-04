using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace E2e.Bdd.Support;

public sealed class JsonHttp
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(60) };

    public void SetBearer(string? token)
    {
        _http.DefaultRequestHeaders.Authorization = string.IsNullOrWhiteSpace(token)
            ? null
            : new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task<JsonElement> SendAsync(
        HttpMethod method,
        string url,
        object? body = null,
        IEnumerable<KeyValuePair<string, string>>? headers = null,
        HttpStatusCode? expectedStatus = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (headers is not null)
        {
            foreach (var (key, value) in headers)
            {
                request.Headers.TryAddWithoutValidation(key, value);
            }
        }

        using var response = await _http.SendAsync(request);
        var raw = await response.Content.ReadAsStringAsync();
        if (expectedStatus is not null)
        {
            if (response.StatusCode != expectedStatus)
            {
                throw new InvalidOperationException(
                    $"{method} {url} → {(int)response.StatusCode} (esperado {(int)expectedStatus}): {raw}");
            }
        }
        else if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"{method} {url} → {(int)response.StatusCode}: {raw}");
        }

        return ParseBody(raw);
    }

    public async Task<(HttpStatusCode Status, JsonElement Body)> PostMultipartAsync(
        string url,
        MultipartFormDataContent content,
        HttpStatusCode expectedStatus)
    {
        using var response = await _http.PostAsync(url, content);
        var raw = await response.Content.ReadAsStringAsync();
        if (response.StatusCode != expectedStatus)
        {
            throw new InvalidOperationException(
                $"POST multipart {url} → {(int)response.StatusCode} (esperado {(int)expectedStatus}): {raw}");
        }

        return (response.StatusCode, ParseBody(raw));
    }

    public async Task<(HttpStatusCode Status, string? ContentType, byte[] Bytes)> GetBytesAsync(string url)
    {
        using var response = await _http.GetAsync(url);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        if (!response.IsSuccessStatusCode)
        {
            var raw = System.Text.Encoding.UTF8.GetString(bytes);
            throw new InvalidOperationException(
                $"GET {url} → {(int)response.StatusCode}: {raw}");
        }

        return (response.StatusCode, response.Content.Headers.ContentType?.MediaType, bytes);
    }

    public Task<JsonElement> GetAsync(
        string url,
        IEnumerable<KeyValuePair<string, string>>? headers = null) =>
        SendAsync(HttpMethod.Get, url, headers: headers);

    public Task<JsonElement> PostAsync(
        string url,
        object? body = null,
        HttpStatusCode? expectedStatus = null) =>
        SendAsync(HttpMethod.Post, url, body, expectedStatus: expectedStatus);

    private static JsonElement ParseBody(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<JsonElement>(raw, JsonOptions);
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(raw);
        }
    }
}
