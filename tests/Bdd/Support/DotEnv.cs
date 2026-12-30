namespace E2e.Bdd.Support;

internal static class DotEnv
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Values = new(Load);

    public static string? Get(string name) =>
        Values.Value.TryGetValue(name, out var value) && value.Length > 0 ? value : null;

    private static Dictionary<string, string> Load()
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var path = Find();
        if (path is null)
        {
            return values;
        }

        foreach (var line in File.ReadLines(path))
        {
            var separator = line.IndexOf('=');
            if (separator <= 0 || line.StartsWith('#'))
            {
                continue;
            }

            values[line[..separator].Trim()] = line[(separator + 1)..].Trim().Trim('"', '\'');
        }

        return values;
    }

    private static string? Find()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "docker-compose.yml")))
            {
                var path = Path.Combine(dir.FullName, ".env");
                return File.Exists(path) ? path : null;
            }
        }

        return null;
    }
}
