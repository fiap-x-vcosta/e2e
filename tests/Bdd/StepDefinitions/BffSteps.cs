using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using E2e.Bdd.Support;
using Reqnroll;

namespace E2e.Bdd.StepDefinitions;

[Binding]
public sealed class BffSteps(JsonHttp http, AuthContext ctx)
{
    [When(@"registro um usuário via BFF com senha ""(.*)""")]
    public async Task QuandoRegistroViaBff(string senha)
    {
        ctx.Senha = senha;
        ctx.Email = $"e2e.bff.{ctx.Suffix}@fiap-x.local";
        http.SetBearer(null);

        var body = await http.PostAsync(
            $"{ServiceUrls.Bff}/auth/registro",
            new { email = ctx.Email, senha = ctx.Senha });

        ctx.Token = body.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Registro BFF sem token.");
        ctx.UserId = JwtPayload.ReadSub(ctx.Token);
    }

    [When(@"faço login via BFF com o mesmo e-mail e senha ""(.*)""")]
    public async Task QuandoLoginViaBff(string senha)
    {
        http.SetBearer(null);
        var body = await http.PostAsync(
            $"{ServiceUrls.Bff}/auth/login",
            new { email = ctx.Email, senha });

        ctx.Token = body.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Login BFF sem token.");
    }

    [When("envio um vídeo de amostra via BFF")]
    public async Task QuandoEnvioVideoViaBff() =>
        await EnviarVideoAsync(ServiceUrls.SampleMp4Path, "sample.mp4");

    [When("envio um vídeo longo de amostra via BFF para cancelamento")]
    public async Task QuandoEnvioVideoCancelViaBff() =>
        await EnviarVideoAsync(ServiceUrls.SampleCancelMp4Path, "sample-cancel.mp4");

    [When("o processamento conclui o vídeo via BFF")]
    public async Task QuandoProcessamentoConcluiViaBff() =>
        await WaitVideoStatusAsync(ctx.VideoId, "Sucesso", TimeSpan.FromSeconds(120));

    [When("a triagem conclui o vídeo via BFF")]
    public async Task QuandoTriagemConcluiViaBff() =>
        await WaitVideoStatusAsync(ctx.VideoId, "Enfileirado", TimeSpan.FromSeconds(90));

    [When("o progresso BFF do vídeo fica disponível")]
    public async Task QuandoProgressoDisponivel()
    {
        http.SetBearer(ctx.Token);
        var deadline = DateTime.UtcNow.AddSeconds(60);
        Exception? last = null;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                await http.GetAsync($"{ServiceUrls.Bff}/videos/{ctx.VideoId:D}/progresso");
                return;
            }
            catch (Exception ex)
            {
                last = ex;
                await Task.Delay(TimeSpan.FromMilliseconds(500));
            }
        }

        throw new TimeoutException(
            $"Progresso BFF não disponível para {ctx.VideoId} em 60s.", last);
    }

    [When("solicito cancelamento do vídeo via BFF")]
    public async Task QuandoCanceloViaBff()
    {
        http.SetBearer(ctx.Token);
        await http.PostAsync(
            $"{ServiceUrls.Bff}/videos/{ctx.VideoId:D}/cancelamento",
            expectedStatus: HttpStatusCode.Accepted);
    }

    [Then("o cancelamento via BFF é aceito")]
    public async Task EntaoCancelamentoAceitoViaBff()
    {
        http.SetBearer(ctx.Token);
        var list = await http.GetAsync($"{ServiceUrls.Bff}/videos?limit=20");
        if (!TryFindVideo(list, ctx.VideoId, out var status, out _)
            || !string.Equals(status, "CancelamentoSolicitado", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Cancelamento BFF não refletido: status={status ?? "(ausente)"}.");
        }

        ctx.VideoStatus = status!;
    }

    [When("o cancelamento é confirmado via BFF")]
    public async Task QuandoCancelamentoConfirmadoViaBff() =>
        await WaitVideoStatusAsync(ctx.VideoId, "Cancelado", TimeSpan.FromSeconds(90));

    [Then(@"a listagem BFF mostra status ""(.*)""")]
    public void EntaoListagemStatus(string statusEsperado)
    {
        if (!string.Equals(ctx.VideoStatus, statusEsperado, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Status BFF divergente: esperado {statusEsperado}, obtido {ctx.VideoStatus}.");
        }
    }

    [Then(@"o progresso BFF do vídeo está em (\d+)")]
    public async Task EntaoProgressoBff(int progressoEsperado)
    {
        http.SetBearer(ctx.Token);
        var body = await http.GetAsync($"{ServiceUrls.Bff}/videos/{ctx.VideoId:D}/progresso");
        var pct = body.TryGetProperty("progressoPercentual", out var p) && p.ValueKind == JsonValueKind.Number
            ? p.GetDouble()
            : double.NaN;
        if (Math.Abs(pct - progressoEsperado) > 0.01)
        {
            throw new InvalidOperationException(
                $"Progresso BFF divergente: esperado {progressoEsperado}, obtido {pct}.");
        }
    }

    [Then("consigo obter a URL assinada do zip via BFF")]
    public async Task EntaoZipViaBff()
    {
        http.SetBearer(ctx.Token);
        var body = await http.GetAsync($"{ServiceUrls.Bff}/videos/{ctx.VideoId:D}/download");
        var url = body.TryGetProperty("signedUrl", out var u) ? u.GetString() : null;
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new InvalidOperationException("signedUrl do zip ausente no BFF.");
        }
    }

    private async Task EnviarVideoAsync(string path, string fileName)
    {
        if (string.IsNullOrWhiteSpace(ctx.Token))
        {
            throw new InvalidOperationException("Token ausente antes do upload via BFF.");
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
            $"{ServiceUrls.Bff}/videos",
            content,
            HttpStatusCode.Accepted);

        ctx.VideoId = body.GetProperty("videoId").GetGuid();
    }

    private async Task WaitVideoStatusAsync(Guid videoId, string expected, TimeSpan timeout)
    {
        http.SetBearer(ctx.Token);
        var deadline = DateTime.UtcNow.Add(timeout);
        string? last = null;
        while (DateTime.UtcNow < deadline)
        {
            var list = await http.GetAsync($"{ServiceUrls.Bff}/videos?limit=20");
            if (TryFindVideo(list, videoId, out var status, out var thumbs)
                && string.Equals(status, expected, StringComparison.Ordinal))
            {
                ctx.VideoStatus = status!;
                ctx.ThumbUrls = thumbs;
                return;
            }

            last = status;
            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        throw new TimeoutException(
            $"BFF: vídeo {videoId} não chegou a {expected} em {timeout.TotalSeconds}s (último: {last ?? "(ausente)"}).");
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
