using System.Net;
using System.Text.Json;
using E2e.Bdd.Support;
using Reqnroll;

namespace E2e.Bdd.StepDefinitions;

[Binding]
public sealed class BackofficeSteps(JsonHttp http, AuthContext ctx)
{
    private static readonly string[] CamposDeLimite =
    [
        "maxUploadMbMes",
        "maxVideoMb",
        "maxZipsRetidosMb",
        "maxRetencaoDias",
        "classePrioridade"
    ];

    [When("faço login no backoffice como administrador")]
    public async Task QuandoLoginAdmin()
    {
        http.SetBearer(null);
        var body = await http.PostAsync(
            $"{ServiceUrls.BffAdmin}/auth/login",
            new { email = ServiceUrls.SeedAdminEmail, senha = ServiceUrls.SeedAdminSenha },
            HttpStatusCode.OK);

        ctx.AdminToken = body.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Login do backoffice sem token.");
    }

    [When(@"atribuo o plano ""(.*)"" ao usuário no backoffice")]
    public async Task QuandoAtribuoPlano(string plano)
    {
        http.SetBearer(ctx.AdminToken);
        await http.SendAsync(
            HttpMethod.Put,
            PlanoDoUsuarioUrl(),
            new { plano },
            expectedStatus: HttpStatusCode.OK);
    }

    [Then(@"o token do backoffice tem role ""(.*)""")]
    public void EntaoTokenBackofficeTemRole(string role) => AssertRole(ctx.AdminToken, role);

    [Then(@"o token do usuário tem role ""(.*)""")]
    public void EntaoTokenUsuarioTemRole(string role) => AssertRole(ctx.Token, role);

    [Then(@"a listagem do backoffice mostra o usuário com plano ""(.*)""")]
    public async Task EntaoListagemMostraPlano(string plano)
    {
        http.SetBearer(ctx.AdminToken);
        var page = await http.GetAsync(
            $"{ServiceUrls.BffAdmin}/usuarios?limit=20&email={Uri.EscapeDataString(ctx.Email)}");

        var usuario = page.GetProperty("items")
            .EnumerateArray()
            .Where(item => item.GetProperty("userId").GetGuid() == ctx.UserId)
            .Select(item => (JsonElement?)item)
            .SingleOrDefault()
            ?? throw new InvalidOperationException($"Usuário {ctx.UserId} ausente na listagem do backoffice.");

        AssertIgual("e-mail", ctx.Email, usuario.GetProperty("email").GetString());
        AssertIgual("plano", plano, usuario.GetProperty("plano").GetString());
    }

    [Then(@"os limites efetivos do usuário são os do plano ""(.*)""")]
    public async Task EntaoLimitesSaoDoPlano(string plano)
    {
        http.SetBearer(ctx.AdminToken);
        var oferta = await http.GetAsync($"{ServiceUrls.BffAdmin}/planos/{plano}");
        var limites = await ObterLimitesAsync();

        AssertIgual("plano", plano, limites.GetProperty("plano").GetString());
        foreach (var campo in CamposDeLimite)
        {
            AssertIgual(
                campo,
                oferta.GetProperty(campo).GetInt32(),
                limites.GetProperty(campo).GetInt32());
        }
    }

    [Then(@"o plano efetivo do usuário é ""(.*)""")]
    public async Task EntaoPlanoEfetivo(string plano)
    {
        var limites = await ObterLimitesAsync();
        AssertIgual("plano", plano, limites.GetProperty("plano").GetString());
    }

    [Then(@"o login no backoffice com a conta do usuário responde (\d+)")]
    public async Task EntaoLoginDoUsuarioResponde(int status)
    {
        http.SetBearer(null);
        await http.PostAsync(
            $"{ServiceUrls.BffAdmin}/auth/login",
            new { email = ctx.Email, senha = ctx.Senha },
            (HttpStatusCode)status);
    }

    [Then(@"a listagem do backoffice com o token do usuário responde (\d+)")]
    public Task EntaoListagemComTokenDoUsuarioResponde(int status) =>
        AssertListagemRespondeAsync(ctx.Token, status);

    [Then(@"a listagem do backoffice sem token responde (\d+)")]
    public Task EntaoListagemSemTokenResponde(int status) =>
        AssertListagemRespondeAsync(null, status);

    [Then(@"a atribuição do plano ""(.*)"" com o token do usuário responde (\d+)")]
    public async Task EntaoAtribuicaoComTokenDoUsuarioResponde(string plano, int status)
    {
        http.SetBearer(ctx.Token);
        await http.SendAsync(
            HttpMethod.Put,
            PlanoDoUsuarioUrl(),
            new { plano },
            expectedStatus: (HttpStatusCode)status);
    }

    private string PlanoDoUsuarioUrl() => $"{ServiceUrls.BffAdmin}/usuarios/{ctx.UserId:D}/plano";

    private async Task AssertListagemRespondeAsync(string? token, int status)
    {
        http.SetBearer(token);
        await http.SendAsync(
            HttpMethod.Get,
            $"{ServiceUrls.BffAdmin}/usuarios?limit=20",
            expectedStatus: (HttpStatusCode)status);
    }

    private async Task<JsonElement> ObterLimitesAsync()
    {
        http.SetBearer(null);
        return await http.GetAsync(
            $"{ServiceUrls.Assinatura}/system/assinatura/limites/{ctx.UserId:D}",
            [
                new KeyValuePair<string, string>("X-Service-Key", ServiceUrls.ServiceAuthKey)
            ]);
    }

    private static void AssertRole(string token, string esperado) =>
        AssertIgual("role", esperado, JwtPayload.ReadRole(token));

    private static void AssertIgual<T>(string campo, T esperado, T obtido)
    {
        if (!EqualityComparer<T>.Default.Equals(esperado, obtido))
        {
            throw new InvalidOperationException(
                $"{campo} divergente: esperado {esperado}, obtido {obtido}.");
        }
    }
}
