using System.Text.Json;
using E2e.Bdd.Support;
using Reqnroll;

namespace E2e.Bdd.StepDefinitions;

[Binding]
public sealed class AutenticacaoSteps(JsonHttp http, AuthContext ctx)
{
    [Given("que o compose e2e está saudável")]
    public async Task DadoComposeSaudavel()
    {
        await AssertHealthAsync($"{ServiceUrls.Autenticacao}/autenticacao/health");
        await AssertHealthAsync($"{ServiceUrls.Upload}/upload/health");
        await AssertHealthAsync($"{ServiceUrls.Processamento}/processamento/health");
        await AssertHealthAsync($"{ServiceUrls.Bff}/health");
        await AssertHealthAsync($"{ServiceUrls.Notificacao}/notificacao/health");
        await AssertHealthAsync($"{ServiceUrls.Assinatura}/assinatura/health");
        await AssertHealthAsync($"{ServiceUrls.BffAdmin}/health");
    }

    [When(@"registro um usuário com senha ""(.*)""")]
    public async Task QuandoRegistro(string senha)
    {
        ctx.Senha = senha;
        ctx.Email = $"e2e.{ctx.Suffix}@fiap-x.local";
        http.SetBearer(null);

        var body = await http.PostAsync(
            $"{ServiceUrls.Autenticacao}/autenticacao/registro",
            new { email = ctx.Email, senha = ctx.Senha });

        ctx.Token = body.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Registro sem token.");
        ctx.UserId = JwtPayload.ReadSub(ctx.Token);
    }

    [Then("recebo um JWT com subject do usuário")]
    public void EntaoJwtComSubject()
    {
        if (ctx.UserId == Guid.Empty || string.IsNullOrWhiteSpace(ctx.Token))
        {
            throw new InvalidOperationException("Token/userId ausentes após registro.");
        }
    }

    [Then("o JWKS publica ao menos uma chave RSA")]
    public async Task EntaoJwks()
    {
        var jwks = await http.GetAsync($"{ServiceUrls.Autenticacao}/autenticacao/.well-known/jwks.json");
        if (!jwks.TryGetProperty("keys", out var keys)
            || keys.ValueKind != JsonValueKind.Array
            || keys.GetArrayLength() < 1)
        {
            throw new InvalidOperationException("JWKS sem chaves.");
        }

        var first = keys[0];
        var kty = first.TryGetProperty("kty", out var k) ? k.GetString() : null;
        if (!string.Equals(kty, "RSA", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"JWKS kty inesperado: {kty}");
        }
    }

    [When(@"faço login com o mesmo e-mail e senha ""(.*)""")]
    public async Task QuandoLogin(string senha)
    {
        http.SetBearer(null);
        var body = await http.PostAsync(
            $"{ServiceUrls.Autenticacao}/autenticacao/login",
            new { email = ctx.Email, senha });

        ctx.Token = body.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Login sem token.");
    }

    [Then("recebo um JWT com o mesmo subject")]
    public void EntaoMesmoSubject()
    {
        var userId = JwtPayload.ReadSub(ctx.Token);
        if (userId != ctx.UserId)
        {
            throw new InvalidOperationException(
                $"Subject divergente: esperado {ctx.UserId}, obtido {userId}.");
        }
    }

    [When("consulto o e-mail do usuário via SystemApi")]
    public async Task QuandoConsultaEmail()
    {
        var body = await http.GetAsync(
            $"{ServiceUrls.Autenticacao}/system/autenticacao/usuarios/{ctx.UserId:D}/email",
            [
                new KeyValuePair<string, string>("X-Service-Key", ServiceUrls.ServiceAuthKey)
            ]);

        ctx.ResolvedEmail = body.GetProperty("email").GetString()
            ?? throw new InvalidOperationException("SystemApi sem email.");
    }

    [Then("o e-mail retornado é o e-mail registrado")]
    public void EntaoEmailRegistrado()
    {
        if (!string.Equals(ctx.ResolvedEmail, ctx.Email, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"E-mail divergente: esperado {ctx.Email}, obtido {ctx.ResolvedEmail}.");
        }
    }

    private async Task AssertHealthAsync(string url)
    {
        var health = await http.GetAsync(url);
        if (health.ValueKind == JsonValueKind.String
            && !string.Equals(health.GetString(), "OK", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Health inesperado em {url}: {health}");
        }
    }
}
