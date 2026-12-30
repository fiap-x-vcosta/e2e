using System.Text;
using System.Text.Json;

namespace E2e.Bdd.Support;

internal static class JwtPayload
{
    public static Guid ReadSub(string token)
    {
        if (!Guid.TryParse(ReadClaim(token, "sub"), out var userId))
        {
            throw new InvalidOperationException("JWT sem claim sub UUID.");
        }

        return userId;
    }

    public static string ReadRole(string token) =>
        ReadClaim(token, "role")
        ?? throw new InvalidOperationException("JWT sem claim role.");

    private static string? ReadClaim(string token, string name)
    {
        var parts = token.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            throw new InvalidOperationException("JWT inválido.");
        }

        var payload = parts[1]
            .Replace('-', '+')
            .Replace('_', '/');
        switch (payload.Length % 4)
        {
            case 2:
                payload += "==";
                break;
            case 3:
                payload += "=";
                break;
        }

        var json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty(name, out var claim) ? claim.GetString() : null;
    }
}
