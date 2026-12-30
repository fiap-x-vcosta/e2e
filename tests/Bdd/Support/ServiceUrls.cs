namespace E2e.Bdd.Support;

internal static class ServiceUrls
{
    public static string Autenticacao { get; } = Env("E2E_AUTENTICACAO_URL", "http://localhost:8081");

    public static string Upload { get; } = Env("E2E_UPLOAD_URL", "http://localhost:8082");

    public static string Processamento { get; } = Env("E2E_PROCESSAMENTO_URL", "http://localhost:8083");

    public static string Bff { get; } = Env("E2E_BFF_URL", "http://localhost:8084/bff");

    public static string Notificacao { get; } = Env("E2E_NOTIFICACAO_URL", "http://localhost:8085");

    public static string Assinatura { get; } = Env("E2E_ASSINATURA_URL", "http://localhost:8088");

    public static string BffAdmin { get; } = Env("E2E_BFF_ADMIN_URL", "http://localhost:8089/bff-admin");

    public static string SeedAdminEmail { get; } =
        Env("SEED_ADMIN_EMAIL", DotEnv.Get("SEED_ADMIN_EMAIL") ?? "admin@teste.com");

    public static string SeedAdminSenha =>
        Env("SEED_ADMIN_SENHA", DotEnv.Get("SEED_ADMIN_SENHA") ?? string.Empty) is { Length: > 0 } senha
            ? senha
            : throw new InvalidOperationException(
                "SEED_ADMIN_SENHA ausente: defina no .env do repositório ou no ambiente.");

    public static string NotificacaoConnectionString { get; } = Env(
        "E2E_NOTIFICACAO_CONNECTION",
        "Host=localhost;Port=5432;Database=notificacao;Username=postgres;Password=postgres");

    public static string ServiceAuthKey { get; } =
        Env("SERVICE_AUTH_KEY", "local-service-auth-key-change-me");

    public static string SampleMp4Path { get; } =
        Env(
            "E2E_SAMPLE_MP4",
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample.mp4"));

    public static string SampleCancelMp4Path { get; } =
        Env(
            "E2E_SAMPLE_CANCEL_MP4",
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample-cancel.mp4"));

    private static string Env(string name, string fallback) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : fallback;
}
