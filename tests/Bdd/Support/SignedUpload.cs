using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace E2e.Bdd.Support;

public static class SignedUpload
{
    private const long MaxUploadBytes = 1L * 1024 * 1024 * 1024;

    public static async Task<Guid> CreateSessionAndPutAsync(
        JsonHttp http,
        string sessionUrl,
        string filePath,
        string fileName,
        string contentType = "video/mp4")
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Fixture não encontrada: {filePath}");
        }

        var session = await http.PostAsync(
            sessionUrl,
            new { nomeOriginal = fileName, contentType },
            HttpStatusCode.Accepted);

        var videoId = session.GetProperty("videoId").GetGuid();
        var uploadUrl = session.GetProperty("uploadUrl").GetString()
            ?? throw new InvalidOperationException("uploadUrl ausente na sessão.");

        var bytes = await File.ReadAllBytesAsync(filePath);
        await PutBytesAsync(uploadUrl, bytes, contentType);
        return videoId;
    }

    public static async Task PutBytesAsync(string uploadUrl, byte[] bytes, string contentType)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Headers.TryAddWithoutValidation("x-goog-content-length-range", $"0,{MaxUploadBytes}");

        using var response = await client.PutAsync(uploadUrl, content);
        if (!response.IsSuccessStatusCode)
        {
            var raw = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"PUT signed URL → {(int)response.StatusCode}: {raw}");
        }
    }
}
