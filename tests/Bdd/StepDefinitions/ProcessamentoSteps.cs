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
        var deadline = DateTime.UtcNow.AddSeconds(60);
        Exception? last = null;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                await http.GetAsync(
                    $"{ServiceUrls.Processamento}/system/processamento/videos/{ctx.VideoId:D}/progresso?userId={ctx.UserId:D}",
                    [
                        new KeyValuePair<string, string>("X-Service-Key", ServiceUrls.ServiceAuthKey)
                    ]);
                return;
            }
            catch (Exception ex)
            {
                last = ex;
                await Task.Delay(TimeSpan.FromMilliseconds(500));
            }
        }

        throw new TimeoutException(
            $"Handoff não disponível para {ctx.VideoId} em 60s.", last);
    }

    [When("o processamento está em andamento")]
    public async Task QuandoProcessamentoEmAndamento()
    {
        http.SetBearer(ctx.Token);
        var deadline = DateTime.UtcNow.AddSeconds(90);
        string? last = null;
        while (DateTime.UtcNow < deadline)
        {
            var list = await http.GetAsync($"{ServiceUrls.Upload}/upload/videos?limit=20");
            if (TryFindStatus(list, ctx.VideoId, out var status)
                && status is "ExtraindoFrames" or "CriandoZip")
            {
                ctx.VideoStatus = status;
                return;
            }

            if (status is "Sucesso" or "Falha" or "Cancelado")
            {
                throw new InvalidOperationException(
                    $"Processamento já terminal ({status}) antes do cancelamento para {ctx.VideoId}.");
            }

            last = status;
            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        throw new TimeoutException(
            $"Processamento não entrou em andamento para {ctx.VideoId} em 90s (último: {last ?? "(ausente)"}).");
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
            $"{ServiceUrls.Processamento}/system/processamento/videos/{ctx.VideoId:D}/progresso?userId={ctx.UserId:D}",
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
        http.SetBearer(ctx.Token);
        return await SignedUpload.CreateSessionAndPutAsync(
            http,
            $"{ServiceUrls.Upload}/upload/videos",
            ServiceUrls.SampleMp4Path,
            "sample.mp4");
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
