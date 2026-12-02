using System.Text;
using System.Text.Json;

namespace E2e.Bdd.Support;

internal static class JwtPayload
{
    public static Guid ReadSub(string token)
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
        if (!doc.RootElement.TryGetProperty("sub", out var sub)
            || sub.GetString() is not { Length: > 0 } value
            || !Guid.TryParse(value, out var userId))
        {
            throw new InvalidOperationException("JWT sem claim sub UUID.");
        }

        return userId;
    }
}
