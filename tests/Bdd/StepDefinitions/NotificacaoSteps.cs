using System.Net;
using System.Text;
using System.Text.Json;
using E2e.Bdd.Support;
using Reqnroll;

namespace E2e.Bdd.StepDefinitions;

[Binding]
public sealed class NotificacaoSteps(JsonHttp http, AuthContext ctx)
{
    [When("envio um arquivo inválido para upload")]
    public async Task QuandoEnvioArquivoInvalido()
    {
        if (string.IsNullOrWhiteSpace(ctx.Token))
        {
            throw new InvalidOperationException("Token ausente antes do upload.");
        }

        http.SetBearer(ctx.Token);
        var session = await http.PostAsync(
            $"{ServiceUrls.Upload}/upload/videos",
            new { nomeOriginal = "invalido.mp4", contentType = "video/mp4" },
            HttpStatusCode.Accepted);
        ctx.VideoId = session.GetProperty("videoId").GetGuid();
        var uploadUrl = session.GetProperty("uploadUrl").GetString()
            ?? throw new InvalidOperationException("uploadUrl ausente.");
        await SignedUpload.PutBytesAsync(
            uploadUrl,
            Encoding.UTF8.GetBytes("isto-nao-e-um-video"),
            "video/mp4");
    }

    [When("a triagem rejeita o vídeo")]
    public async Task QuandoTriagemRejeita()
    {
        http.SetBearer(ctx.Token);
        var deadline = DateTime.UtcNow.AddSeconds(90);
        string? last = null;
        while (DateTime.UtcNow < deadline)
        {
            var list = await http.GetAsync($"{ServiceUrls.Upload}/upload/videos?limit=20");
            if (TryFindStatus(list, ctx.VideoId, out var status)
                && string.Equals(status, "RejeitadoNaTriagem", StringComparison.Ordinal))
            {
                ctx.VideoStatus = status!;
                return;
            }

            last = status;
            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        throw new TimeoutException(
            $"Vídeo {ctx.VideoId} não foi rejeitado na triagem em 90s (último: {last ?? "(ausente)"}).");
    }

    [Then(@"o outbox de e-mail do usuário tem template ""(.*)"" com status Sent")]
    public async Task EntaoOutboxComTemplateSent(string templateName) =>
        await NotificacaoOutbox.WaitSentAsync(ctx.UserId, templateName, TimeSpan.FromSeconds(60));

    [Then("o outbox de e-mail do usuário permanece vazio")]
    public async Task EntaoOutboxVazio() =>
        await NotificacaoOutbox.AssertEmptyAsync(ctx.UserId, TimeSpan.FromSeconds(15));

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
