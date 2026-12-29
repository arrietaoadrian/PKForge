namespace PKForge.Domain;

/// <summary>Cuenta como lo diría una frase.</summary>
public static class Words
{
    // Invariables (o que ya se escriben igual en singular y plural).
    private static readonly string[] Alike = ["Pokémon", "Pokédex", "Mega", "variocolor", "gratis"];

    /// <summary>"1 objeto", "3 objetos", "3 Pokémon".</summary>
    public static string Count(int n, string one)
    {
        ArgumentException.ThrowIfNullOrEmpty(one);
        one = Translate(one);
        return Count(n, one, Array.Exists(Alike, word => one.EndsWith(word, StringComparison.Ordinal)) ? one : Plural(one));
    }

    /// <summary>Cuando el plural no es solo añadir una s: "1 copia", "2 copias".</summary>
    public static string Count(int n, string one, string many) => $"{n} {(n == 1 ? Translate(one) : Translate(many))}";

    private static readonly Dictionary<string, string> Nouns = new(StringComparer.Ordinal)
    {
        ["file"] = "archivo", ["files"] = "archivos", ["save"] = "partida", ["saves"] = "partidas",
        ["gift"] = "regalo", ["gifts"] = "regalos", ["event"] = "evento", ["events"] = "eventos",
        ["card"] = "tarjeta", ["cards"] = "tarjetas", ["point"] = "punto", ["points"] = "puntos",
        ["copy"] = "copia", ["copies"] = "copias", ["box"] = "caja", ["boxes"] = "cajas",
        ["item"] = "objeto", ["items"] = "objetos", ["set"] = "conjunto", ["sets"] = "conjuntos",
        ["ribbon"] = "cinta", ["ribbons"] = "cintas", ["move"] = "movimiento", ["moves"] = "movimientos",
        ["slot"] = "ranura", ["slots"] = "ranuras", ["step"] = "paso", ["steps"] = "pasos",
        ["day"] = "día", ["days"] = "días", ["hour"] = "hora", ["hours"] = "horas",
        ["byte"] = "byte", ["bytes"] = "bytes", ["change"] = "cambio", ["changes"] = "cambios",
        ["achievement"] = "logro", ["achievements"] = "logros", ["badge"] = "medalla", ["badges"] = "medallas",
        ["cycle"] = "ciclo", ["cycles"] = "ciclos", ["kind"] = "tipo", ["kinds"] = "tipos",
        ["group"] = "grupo", ["groups"] = "grupos", ["face"] = "cara", ["faces"] = "caras",
        ["egg"] = "huevo", ["eggs"] = "huevos", ["photo"] = "foto", ["photos"] = "fotos",
        ["preset"] = "preajuste", ["presets"] = "preajustes", ["duplicate"] = "duplicado", ["duplicates"] = "duplicados",
        ["restore point"] = "punto de restauración", ["restore points"] = "puntos de restauración",
        ["Showdown set"] = "set de Showdown", ["Showdown sets"] = "sets de Showdown",
        ["unread line"] = "línea sin leer", ["unread lines"] = "líneas sin leer",
        ["new problem"] = "problema nuevo", ["new problems"] = "problemas nuevos",
    };

    private static string Translate(string word) => Nouns.TryGetValue(word, out var es) ? es : word;

    private static string Plural(string one) => one switch
    {
        "punto de restauración" => "puntos de restauración",
        "set de Showdown" => "sets de Showdown",
        "línea sin leer" => "líneas sin leer",
        "problema nuevo" => "problemas nuevos",
        _ => RegularPlural(one),
    };

    private static string RegularPlural(string word)
    {
        if (word.EndsWith('z')) return word[..^1] + "ces";
        if (word.EndsWith("ión", StringComparison.Ordinal)) return word[..^3] + "iones";
        var last = word[^1];
        if (char.ToLowerInvariant(last) is 'a' or 'e' or 'i' or 'o' or 'u' or 'á' or 'é' or 'í' or 'ó' or 'ú' or 'ü')
            return word + "s";
        return word + "es";
    }
}
