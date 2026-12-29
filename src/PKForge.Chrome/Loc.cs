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
        var map = Map;
        if (map.TryGetValue(text, out var es) && es.Length > 0) return es;
        // Labels made of a translated prefix and a dynamic caption ("Filtrar · All", "Tema: Default").
        if (text.Contains(" · ", StringComparison.Ordinal))
        {
            var pieces = text.Split(" · ");
            var changed = false;
            for (var i = 0; i < pieces.Length; i++)
            {
                if (!map.TryGetValue(pieces[i], out var part) || part.Length == 0) continue;
                pieces[i] = part;
                changed = true;
            }
            if (changed) return string.Join(" · ", pieces);
        }
        var colon = text.IndexOf(": ", StringComparison.Ordinal);
        if (colon > 0 && colon < text.Length - 2)
        {
            var head = text[..(colon + 2)];
            var tail = text[(colon + 2)..];
            if (map.TryGetValue(tail, out var tailEs) && tailEs.Length > 0) return head + tailEs;
        }
        return text;
    }
}
