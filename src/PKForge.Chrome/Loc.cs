using System.Text.Json;

namespace PKForge.Chrome;

/// <summary>Spanish display strings. Lookup is only applied where text is shown, never to data keys.</summary>
public static class Loc
{
    private static Dictionary<string, string>? _map;

    private static Dictionary<string, string> Map => _map ??= Load();

    private static Dictionary<string, string> Load()
    {
        try
        {
            using var stream = typeof(Loc).Assembly.GetManifestResourceStream("PKForge.Chrome.es.json");
            if (stream is null) return new Dictionary<string, string>(StringComparer.Ordinal);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    public static string T(string? text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
        return Map.TryGetValue(text, out var es) && es.Length > 0 ? es : text;
    }
}
