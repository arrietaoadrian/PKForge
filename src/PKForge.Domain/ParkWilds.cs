namespace PKForge.Domain;

/// <summary>A Pokémon the player let go into the Wilds, the wild lands beyond the park's woods and
/// shores. It remembers the player, and now and then it comes back to visit.</summary>
public sealed record ParkWildFriend(string Key, string Name, int Species, int Form, bool Shiny, IReadOnlyList<int> Types,
    ParkPersonality Personality, string Trainer, string Game, DateTimeOffset ReleasedAt, int Hearts = 0, int Visits = 0);

/// <summary>
/// The words around letting a Pokémon go and seeing it again: the goodbye, how it comes back
/// in from the wild lands, how it greets you, what it brings, and what people saw of it out there.
/// Lines depend on how long it has been, its types, its temperament and how close you were.
/// </summary>
public static class ParkWilds
{
    /// <summary>The most remembered at once; the oldest move on further when it is full.</summary>
    public const int Capacity = 200;

    /// <summary>The goodbye, when the player releases it to the Wilds.</summary>
    public static string Farewell(ParkWildFriend friend, Random random)
    {
        var name = friend.Name;
        var temperament = ParkLore.TemperamentOf(friend.Species, friend.Personality);
        if (friend.Hearts >= 4)
            return Pick(random,
                $"{name} no irá al principio. Sigue volviendo a tus pies. Al final lo llevas hasta el borde del bosque y se desliza entre los árboles sin mirar atrás, porque mirar atrás sería demasiado difícil.",
                $"{name} presiona su cabeza contra tu mano durante un largo momento, luego se da vuelta y corre hacia los árboles. Al borde del bosque se detiene y grita una vez.");
        return temperament switch
        {
            ParkTemperament.Timid => Pick(random,
                $"{name} duda en el borde del parque, mira las tierras salvajes y luego a ti. Un suave asentimiento es todo lo que necesita. Se adentra de puntillas en la naturaleza.",
                $"{name} se esconde detrás de tus piernas por un rato. Entonces algo cruje en la hierba, algo amistoso, y va a ver."),
            ParkTemperament.Fierce or ParkTemperament.Feisty => Pick(random,
                $"No hace falta decírselo dos veces a {name}. Se adentra en el bosque y se le oye rugir a lo lejos, muy satisfecho de sí mismo.",
                $"{name} te mira fijamente, como diciendo que siempre todo estará bien por sí solo, y se adentra en la Tierra Salvaje."),
            ParkTemperament.Aloof => $"{name} se marcha sin ceremonias. En el borde de los árboles te mueve la cola. Eso es mucho para {name}.",
            ParkTemperament.Mischievous => $"{name} agarra una última baya de tu bolsa al salir y la oyes reír por todo el campo.",
            ParkTemperament.Lazy => $"{name} bosteza, deambula hasta el borde del bosque y se tumba en el primer rayo de sol del otro lado. Las tierras salvajes pueden esperar hasta después de su siesta.",
            _ when friend.Types.Contains(ParkType.Water) => $"{name} nada más allá del final del muelle, chapoteando a medida que avanza, hasta que es solo una onda en el mar.",
            _ when friend.Types.Contains(ParkType.Flying) => $"{name} da dos vueltas a la Cumbre, por encima de tu cabeza, luego sube y sube hasta que es un punto sobre la Tierra Salvaje.",
            _ => Pick(random,
                $"{name} da unos pasos hacia los árboles, te mira una vez y luego sale corriendo para ver qué hay ahí afuera.",
                $"{name} huele el aire de las tierras salvajes, mueve todo su cuerpo y salta hacia las tierras salvajes.")
        };
    }

    /// <summary>Its arrival, for the journal.</summary>
    public static string Arrival(ParkWildFriend friend, DateOnly today) =>
        $"{friend.Name}, a quien dejaste ir {Ago(friend, today)}, regresó de Wilds para visitarte.";

    /// <summary>What the player sees when it walks in: how the Wilds have changed it.</summary>
    public static string Greeting(ParkWildFriend friend, DateOnly today, Random random)
    {
        var name = friend.Name;
        var days = Days(friend, today);
        var change = days switch
        {
            < 2 => "It still looks a little lost out there, but it is fine.",
            < 14 => friend.Types.Contains(ParkType.Water) ? "It smells of the river." :
                friend.Types.Contains(ParkType.Grass) ? "A wildflower is caught on it." :
                friend.Types.Contains(ParkType.Fire) ? "There is soot on its nose, and it looks proud of it." :
                friend.Types.Contains(ParkType.Flying) ? "Its feathers are ruffled from the wind up high." : "There are burrs stuck all over it.",
            < 90 => "Ahora es más fuerte y un poco más salvaje. Tiene cicatrices que antes no tenía e historias con ellas.",
            _ => "Ha pasado mucho tiempo. Ya no es el Pokémon que sueltas, pero sus ojos se iluminan cuando te ve."
        };
        var greet = friend.Hearts >= 3
            ? Pick(random, $"¡Es {name}! Corre directo hacia ti y casi te derriba.", $"¡Es {name}! Acaricia tu mano como si nunca la hubiera dejado.")
            : Pick(random, $"¡Es {name}! Se detiene a unos pasos y te mira, luego se acerca.", $"¡Es {name}! Huele tu mano. Recuerda.");
        return $"{greet} {change}";
    }

    /// <summary>A small thing from the Wilds, brought back for the player.</summary>
    public static ParkTreasure Gift(ParkWildFriend friend, Random random)
    {
        string[] finds = friend.Types.Contains(ParkType.Water) ? ["a pretty shell", "a smooth river stone", "a Mystic Water drop"]
            : friend.Types.Contains(ParkType.Grass) ? ["a Tiny Mushroom", "a four-leaf clover", "a Miracle Seed"]
            : friend.Types.Contains(ParkType.Flying) ? ["a Pretty Feather", "a twig for a nest", "a Sharp Beak"]
            : friend.Types.Contains(ParkType.Rock) || friend.Types.Contains(ParkType.Ground) ? ["a Hard Stone", "a Soft Sand pouch", "a shiny pebble"]
            : ["an Apricorn", "a Tiny Mushroom", "a wild Oran Berry"];
        return new ParkTreasure($"{finds[random.Next(finds.Length)]} (de {friend.Name}, de regreso de la Tierra Salvaje)", 2);
    }

    /// <summary>A sighting, for the story of your absence.</summary>
    public static string Sighting(ParkWildFriend friend, Random random) => friend.Name + " " + (friend.Types.Contains(ParkType.Water)
        ? Pick(random, "was seen swimming upstream with a school of wild Pokémon.", "was spotted sunning itself on a rock by the far river.")
        : friend.Types.Contains(ParkType.Flying) ? Pick(random, "was seen flying with a wild flock over the hills.", "was spotted on the Summit at dawn, watching the park.")
        : Pick(random, "Fue visto al borde del bosque, observando el parque por un rato.", "fue visto en la naturaleza, liderando un pequeño grupo de Pokémon salvajes.",
            "Dejó huellas en el borde del bosque. Nadie lo vio venir o irse."));

    public static string Ago(ParkWildFriend friend, DateOnly today) => Days(friend, today) switch
    {
        0 => "earlier today",
        1 => "yesterday",
        < 14 and var d => $"Hace {d} días",
        < 60 and var d => $"Hace {d / 7} semanas",
        < 365 and var d => $"Hace {d / 30} meses",
        var d => d < 730 ? "over a year ago" : $"Hace {d / 365} años"
    };

    /// <summary>Adds a newly released friend, keeping the most recent <see cref="Capacity"/>.</summary>
    public static IReadOnlyList<ParkWildFriend> Remember(IReadOnlyList<ParkWildFriend> wilds, ParkWildFriend friend) =>
        wilds.Where(w => w.Key != friend.Key).Append(friend).OrderByDescending(w => w.ReleasedAt).Take(Capacity).ToArray();

    private static int Days(ParkWildFriend friend, DateOnly today) => Math.Max(0, today.DayNumber - DateOnly.FromDateTime(friend.ReleasedAt.LocalDateTime).DayNumber);

    private static string Pick(Random random, params string[] lines) => lines[random.Next(lines.Length)];
}
