namespace E2e.Bdd.Support;

internal static class ServiceUrls
{
    public static string Autenticacao { get; } = Env("E2E_AUTENTICACAO_URL", "http://localhost:8081");

    public static string ServiceAuthKey { get; } =
        Env("SERVICE_AUTH_KEY", "local-service-auth-key-change-me");

    private static string Env(string name, string fallback) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : fallback;
}
