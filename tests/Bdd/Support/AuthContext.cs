namespace E2e.Bdd.Support;

public sealed class AuthContext
{
    public string Suffix { get; } = Guid.NewGuid().ToString("N")[..8];

    public string Email { get; set; } = string.Empty;

    public string Senha { get; set; } = string.Empty;

    public string Token { get; set; } = string.Empty;

    public string AdminToken { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public string ResolvedEmail { get; set; } = string.Empty;

    public Guid VideoId { get; set; }

    public Guid VideoIdB { get; set; }

    public string VideoStatus { get; set; } = string.Empty;

    public string VideoStatusB { get; set; } = string.Empty;

    public string[] ThumbUrls { get; set; } = [];
}
