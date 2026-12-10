using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using E2e.Bdd.Support;
using Reqnroll;

namespace E2e.Bdd.StepDefinitions;

[Binding]
public sealed class UploadSteps(JsonHttp http, AuthContext ctx)
{
    [When("envio um vídeo de amostra para upload")]
    public async Task QuandoEnvioVideo() =>
        await EnviarVideoAsync(ServiceUrls.SampleMp4Path, "sample.mp4");

    [When("envio um vídeo longo de amostra para cancelamento")]
    public async Task QuandoEnvioVideoCancelamento() =>
        await EnviarVideoAsync(ServiceUrls.SampleCancelMp4Path, "sample-cancel.mp4");

    private async Task EnviarVideoAsync(string path, string fileName)
    {
        if (string.IsNullOrWhiteSpace(ctx.Token))
        {
            throw new InvalidOperationException("Token ausente antes do upload.");
        }

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Fixture MP4 não encontrada: {path}");
        }

        http.SetBearer(ctx.Token);
        await using var stream = File.OpenRead(path);
        using var content = new MultipartFormDataContent();
        var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("video/mp4");
        content.Add(fileContent, "arquivo", fileName);

        var (_, body) = await http.PostMultipartAsync(
            $"{ServiceUrls.Upload}/upload/videos",
            content,
            HttpStatusCode.Accepted);

        ctx.VideoId = body.GetProperty("videoId").GetGuid();
    }

    [Then("o upload é aceito com um videoId")]
    public void EntaoUploadAceito()
    {
        if (ctx.VideoId == Guid.Empty)
        {
            throw new InvalidOperationException("videoId ausente após upload.");
        }
    }

    [When("a triagem conclui o vídeo")]
    public async Task QuandoTriagemConclui()
    {
        http.SetBearer(ctx.Token);
        var deadline = DateTime.UtcNow.AddSeconds(90);
        while (DateTime.UtcNow < deadline)
        {
            var list = await http.GetAsync($"{ServiceUrls.Upload}/upload/videos?limit=20");
            if (TryFindVideo(list, ctx.VideoId, out var status, out var thumbs)
                && string.Equals(status, "Enfileirado", StringComparison.Ordinal))
            {
                ctx.VideoStatus = status!;
                ctx.ThumbUrls = thumbs;
                return;
            }

            if (status is not null)
            {
                ctx.VideoStatus = status;
            }

            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        throw new TimeoutException(
            $"Triagem não concluiu para {ctx.VideoId} em 90s (último status: {ctx.VideoStatus}).");
    }

    [Then(@"a listagem mostra status ""(.*)"" com (\d+) thumbs")]
    public void EntaoListagemComStatusEThumbs(string statusEsperado, int thumbsEsperadas)
    {
        if (!string.Equals(ctx.VideoStatus, statusEsperado, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Status divergente: esperado {statusEsperado}, obtido {ctx.VideoStatus}.");
        }

        if (ctx.ThumbUrls.Length != thumbsEsperadas)
        {
            throw new InvalidOperationException(
                $"Thumbs divergentes: esperado {thumbsEsperadas}, obtido {ctx.ThumbUrls.Length}.");
        }
    }

    [Then("consigo baixar a thumb 0 como JPEG")]
    public async Task EntaoBaixaThumb0()
    {
        http.SetBearer(ctx.Token);
        var (_, contentType, bytes) = await http.GetBytesAsync(
            $"{ServiceUrls.Upload}/upload/videos/{ctx.VideoId:D}/thumbs/0");

        if (!string.Equals(contentType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Content-Type inesperado: {contentType}");
        }

        if (bytes.Length < 100)
        {
            throw new InvalidOperationException($"Thumb JPEG muito pequena: {bytes.Length} bytes.");
        }
    }

    [When("solicito cancelamento do vídeo")]
    public async Task QuandoCancelo()
    {
        http.SetBearer(ctx.Token);
        await http.PostAsync(
            $"{ServiceUrls.Upload}/upload/videos/{ctx.VideoId:D}/cancelamento",
            expectedStatus: HttpStatusCode.Accepted);
    }

    [Then("o cancelamento é aceito")]
    public async Task EntaoCancelamentoAceito()
    {
        http.SetBearer(ctx.Token);
        var list = await http.GetAsync($"{ServiceUrls.Upload}/upload/videos?limit=20");
        if (!TryFindVideo(list, ctx.VideoId, out var status, out _)
            || !string.Equals(status, "CancelamentoSolicitado", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Cancelamento não refletido: status={status ?? "(ausente)"}.");
        }

        ctx.VideoStatus = status!;
    }

    private static bool TryFindVideo(
        JsonElement list,
        Guid videoId,
        out string? status,
        out string[] thumbs)
    {
        status = null;
        thumbs = [];
        if (!list.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (!item.TryGetProperty("videoId", out var idEl))
            {
                continue;
            }

            var id = idEl.ValueKind switch
            {
                JsonValueKind.String when Guid.TryParse(idEl.GetString(), out var parsed) => parsed,
                _ => idEl.TryGetGuid(out var g) ? g : Guid.Empty
            };

            if (id != videoId)
            {
                continue;
            }

            status = item.TryGetProperty("status", out var st) ? st.GetString() : null;
            if (item.TryGetProperty("thumbs", out var th) && th.ValueKind == JsonValueKind.Array)
            {
                thumbs = th.EnumerateArray()
                    .Select(t => t.GetString() ?? string.Empty)
                    .Where(s => s.Length > 0)
                    .ToArray();
            }

            return true;
        }

        return false;
    }
}
