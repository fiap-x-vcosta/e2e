using System.Net;
using System.Text.Json;
using E2e.Bdd.Support;
using Reqnroll;

namespace E2e.Bdd.StepDefinitions;

[Binding]
public sealed class ProcessamentoSteps(JsonHttp http, AuthContext ctx)
{
    [When("o processamento conclui o vídeo")]
    public async Task QuandoProcessamentoConclui()
    {
        await WaitVideoStatusAsync(ctx.VideoId, "Sucesso", TimeSpan.FromSeconds(120));
    }

    [When("o handoff do processamento está disponível")]
    public async Task QuandoHandoffDisponivel()
    {
        await WaitHandoffCancellavelAsync(TimeSpan.FromSeconds(60));
    }

    [When("solicito cancelamento no instante do handoff")]
    public async Task QuandoCanceloNoHandoff()
    {
        await WaitHandoffCancellavelAsync(TimeSpan.FromSeconds(60));
        http.SetBearer(ctx.Token);
        await http.PostAsync(
            $"{ServiceUrls.Upload}/upload/videos/{ctx.VideoId:D}/cancelamento",
            expectedStatus: HttpStatusCode.Accepted);
    }

    [When("o cancelamento é confirmado")]
    public async Task QuandoCancelamentoConfirmado()
    {
        await WaitVideoStatusAsync(ctx.VideoId, "Cancelado", TimeSpan.FromSeconds(90));
    }

    [Then(@"a listagem mostra status ""(.*)""")]
    public void EntaoListagemComStatus(string statusEsperado)
    {
        if (!string.Equals(ctx.VideoStatus, statusEsperado, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Status divergente: esperado {statusEsperado}, obtido {ctx.VideoStatus}.");
        }
    }

    [Then("o progresso SystemApi do vídeo está em 100")]
    public async Task EntaoProgresso100()
    {
        var body = await http.GetAsync(
            $"{ServiceUrls.Processamento}/system/processamento/videos/{ctx.VideoId:D}/progresso",
            [
                new KeyValuePair<string, string>("X-Service-Key", ServiceUrls.ServiceAuthKey)
            ]);

        var status = body.TryGetProperty("status", out var st)
            ? (st.ValueKind == JsonValueKind.String ? st.GetString() : st.ToString())
            : null;
        var pct = body.TryGetProperty("progressoPercentual", out var p) ? p.GetInt32() : -1;
        if (!string.Equals(status, "Sucesso", StringComparison.Ordinal) || pct != 100)
        {
            throw new InvalidOperationException(
                $"Progresso inesperado: status={status}, progressoPercentual={pct}.");
        }
    }

    [Then("consigo obter a URL assinada do zip")]
    public async Task EntaoZipUrl()
    {
        var body = await http.GetAsync(
            $"{ServiceUrls.Processamento}/system/processamento/videos/{ctx.VideoId:D}/zip?userId={ctx.UserId:D}",
            [
                new KeyValuePair<string, string>("X-Service-Key", ServiceUrls.ServiceAuthKey)
            ]);

        var url = body.TryGetProperty("signedUrl", out var u) ? u.GetString() : null;
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new InvalidOperationException("signedUrl do zip ausente.");
        }
    }

    [When("envio dois vídeos de amostra para upload")]
    public async Task QuandoEnvioDoisVideos()
    {
        if (string.IsNullOrWhiteSpace(ctx.Token))
        {
            throw new InvalidOperationException("Token ausente antes do upload.");
        }

        if (!File.Exists(ServiceUrls.SampleMp4Path))
        {
            throw new FileNotFoundException(
                $"Fixture MP4 não encontrada: {ServiceUrls.SampleMp4Path}");
        }

        http.SetBearer(ctx.Token);
        ctx.VideoId = await UploadSampleAsync();
        ctx.VideoIdB = await UploadSampleAsync();
    }

    [When("o processamento conclui os dois vídeos")]
    public async Task QuandoProcessamentoConcluiDois()
    {
        await WaitVideoStatusAsync(ctx.VideoId, "Sucesso", TimeSpan.FromSeconds(180));
        await WaitVideoStatusAsync(ctx.VideoIdB, "Sucesso", TimeSpan.FromSeconds(180));
    }

    [Then(@"ambos os vídeos estão com status ""(.*)""")]
    public void EntaoAmbosComStatus(string statusEsperado)
    {
        if (!string.Equals(ctx.VideoStatus, statusEsperado, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Status do vídeo A divergente: esperado {statusEsperado}, obtido {ctx.VideoStatus}.");
        }

        if (!string.Equals(ctx.VideoStatusB, statusEsperado, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Status do vídeo B divergente: esperado {statusEsperado}, obtido {ctx.VideoStatusB}.");
        }
    }

    private async Task<Guid> UploadSampleAsync()
    {
        await using var stream = File.OpenRead(ServiceUrls.SampleMp4Path);
        using var content = new MultipartFormDataContent();
        var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("video/mp4");
        content.Add(fileContent, "file", "sample.mp4");

        var (_, body) = await http.PostMultipartAsync(
            $"{ServiceUrls.Upload}/upload/videos",
            content,
            HttpStatusCode.Accepted);

        return body.GetProperty("videoId").GetGuid();
    }

    private async Task WaitHandoffCancellavelAsync(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        Exception? last = null;
        string? lastStatus = null;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var body = await http.GetAsync(
                    $"{ServiceUrls.Processamento}/system/processamento/videos/{ctx.VideoId:D}/progresso",
                    [
                        new KeyValuePair<string, string>("X-Service-Key", ServiceUrls.ServiceAuthKey)
                    ]);

                lastStatus = body.TryGetProperty("status", out var st)
                    ? (st.ValueKind == JsonValueKind.String ? st.GetString() : st.ToString())
                    : null;

                if (string.Equals(lastStatus, "Enfileirado", StringComparison.Ordinal)
                    || string.Equals(lastStatus, "Processando", StringComparison.Ordinal))
                {
                    return;
                }

                if (string.Equals(lastStatus, "Sucesso", StringComparison.Ordinal)
                    || string.Equals(lastStatus, "Falha", StringComparison.Ordinal)
                    || string.Equals(lastStatus, "Cancelado", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Handoff já terminal ({lastStatus}); janela de cancelamento perdida.");
                }
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception ex)
            {
                last = ex;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        throw new TimeoutException(
            $"Handoff cancelável não disponível para {ctx.VideoId} em {timeout.TotalSeconds}s (último status: {lastStatus ?? "(ausente)"}).",
            last);
    }

    private async Task WaitVideoStatusAsync(Guid videoId, string expected, TimeSpan timeout)
    {
        http.SetBearer(ctx.Token);
        var deadline = DateTime.UtcNow.Add(timeout);
        string? last = null;
        while (DateTime.UtcNow < deadline)
        {
            var list = await http.GetAsync($"{ServiceUrls.Upload}/upload/videos?limit=20");
            if (TryFindStatus(list, videoId, out var status)
                && string.Equals(status, expected, StringComparison.Ordinal))
            {
                if (videoId == ctx.VideoId)
                {
                    ctx.VideoStatus = status!;
                }

                if (videoId == ctx.VideoIdB)
                {
                    ctx.VideoStatusB = status!;
                }

                return;
            }

            last = status;
            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        throw new TimeoutException(
            $"Vídeo {videoId} não chegou a {expected} em {timeout.TotalSeconds}s (último: {last ?? "(ausente)"}).");
    }

    private static bool TryFindStatus(JsonElement list, Guid videoId, out string? status)
    {
        status = null;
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
            return true;
        }

        return false;
    }
}
