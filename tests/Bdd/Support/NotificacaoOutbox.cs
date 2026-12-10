using Npgsql;

namespace E2e.Bdd.Support;

internal static class NotificacaoOutbox
{
    private const short StatusSent = 2;

    private static readonly IReadOnlyDictionary<string, short> TemplateIds =
        new Dictionary<string, short>(StringComparer.Ordinal)
        {
            ["VideoUploadFalha"] = 1,
            ["VideoProcessamentoSucesso"] = 2,
            ["VideoProcessamentoFalha"] = 3
        };

    public static async Task WaitSentAsync(
        Guid userId,
        string templateName,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        if (!TemplateIds.TryGetValue(templateName, out var templateId))
        {
            throw new ArgumentOutOfRangeException(nameof(templateName), templateName, "Template desconhecido.");
        }

        var deadline = DateTime.UtcNow.Add(timeout);
        while (DateTime.UtcNow < deadline)
        {
            var count = await CountAsync(userId, templateId, StatusSent, cancellationToken);
            if (count > 0)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }

        throw new TimeoutException(
            $"Outbox sem Sent para userId={userId}, template={templateName} em {timeout.TotalSeconds}s.");
    }

    public static async Task AssertEmptyAsync(
        Guid userId,
        TimeSpan settle,
        CancellationToken cancellationToken = default)
    {
        await Task.Delay(settle, cancellationToken);
        var count = await CountAsync(userId, templateId: null, status: null, cancellationToken);
        if (count > 0)
        {
            throw new InvalidOperationException(
                $"Outbox deveria estar vazio para userId={userId}, mas tem {count} registro(s).");
        }
    }

    private static async Task<long> CountAsync(
        Guid userId,
        short? templateId,
        short? status,
        CancellationToken cancellationToken)
    {
        await using var conn = new NpgsqlConnection(ServiceUrls.NotificacaoConnectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText =
            """
            SELECT COUNT(*)::bigint
            FROM email_outbox
            WHERE "UserId" = @userId
            """;
        cmd.Parameters.AddWithValue("userId", userId);

        if (templateId is not null)
        {
            cmd.CommandText += """ AND "TemplateId" = @templateId""";
            cmd.Parameters.AddWithValue("templateId", templateId.Value);
        }

        if (status is not null)
        {
            cmd.CommandText += """ AND "Status" = @status""";
            cmd.Parameters.AddWithValue("status", status.Value);
        }

        var result = await cmd.ExecuteScalarAsync(cancellationToken);
        return result is long n ? n : Convert.ToInt64(result);
    }
}
