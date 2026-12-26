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
        return Count(n, one, Array.Exists(Alike, word => one.EndsWith(word, StringComparison.Ordinal)) ? one : Plural(one));
    }

    /// <summary>Cuando el plural no es solo añadir una s: "1 copia", "2 copias".</summary>
    public static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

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
