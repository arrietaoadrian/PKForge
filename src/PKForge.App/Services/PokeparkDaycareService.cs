using System.Security.Cryptography;
using System.Text.Json;
using PKForge.App.ViewModels;
using PKForge.Domain;
using PKForge.Engine;

namespace PKForge.App.Services;

/// <summary>A resident left at the Poképark daycare: since when, and a fingerprint of its data at
/// check-in, so the daycare only ever writes back to the very Pokémon it was given.</summary>
public sealed record ParkStay(string ResidentId, DateTimeOffset Since, string? Fingerprint);

/// <summary>
/// The Poképark daycare against the player's real Pokémon. A stay earns EXP by the hour, as far as
/// the Pokémon's own game allows (<see cref="ParkDaycareService"/>); on pick-up the EXP goes back
/// to its save slot or Bank entry when the player allows it and the Pokémon has not changed since.
/// Eggs from two guests go to the Bank. With write-back off, everything stays in the park.
/// </summary>
public sealed class PokeparkDaycareService(PokeparkService park, IBankService bank, ISaveEngine engine, BoxBrowserViewModel boxes)
{
    private const string Key = "pkforge.pokepark.daycare.v1";
    public const int Capacity = 4;

    /// <summary>EXP per hour of stay: about a walk's worth of steps.</summary>
    public const uint ExpPerHour = 500;

    private sealed record State(ParkStay[] Stays, string[]? Egg);

    private static State Load()
    {
        try { return JsonSerializer.Deserialize<State>(Preferences.Default.Get(Key, "")) ?? new([], null); }
        catch (JsonException) { return new([], null); }
    }

    private static void Save(State state) => Preferences.Default.Set(Key, JsonSerializer.Serialize(state));

    public IReadOnlyList<ParkStay> Stays => Load().Stays;

    public bool IsGuest(string id) => Load().Stays.Any(s => s.ResidentId == id);

    /// <summary>Whether Blissey keeps an egg, read without starting the park (for Home's tag).</summary>
    public static bool EggWaiting => Load().Egg is [_, _];

    /// <summary>The egg Blissey is keeping, if any (the two parents' ids).</summary>
    public (string First, string Second)? Egg => Load().Egg is [var a, var b] ? (a, b) : null;

    public void KeepEgg((string First, string Second)? egg) => Save(Load() with { Egg = egg is { } e ? [e.First, e.Second] : null });

    public static bool WritesBack(PokeparkSettings settings) => settings.DaycareWritesBack;

    /// <summary>Leaves a resident at the daycare.</summary>
    public string CheckIn(ParkPokemon mon)
    {
        var state = Load();
        if (state.Stays.Any(s => s.ResidentId == mon.Id)) return $"{mon.Name} ya está en la guardería.";
        if (state.Stays.Length >= Capacity) return $"La guardería está llena: Blissey puede cuidar a {Capacity} a la vez.";
        var source = park.SourceOf(mon);
        Save(state with { Stays = [.. state.Stays, new ParkStay(mon.Id, DateTimeOffset.Now, source is null ? null : Fingerprint(source.Data))] });
        var rules = source is null ? null : ParkDaycareService.RulesFor(source.Data, source.Format);
        var note = rules switch
        {
            null => "Su guardado no está abierto, por lo que todo lo que aprenda aquí permanecerá en el parque.",
            { Grows: true } => "It will grow a little for every hour it stays.",
            { Breeds: true } => "Su juego tiene una guardería, no una guardería: no ganará EXP, pero puede encontrar un compañero.",
            _ => "Su juego no tiene guardería, por lo que es feriado: no hay EXP, no hay huevos."
        };
        return $"Blissey toma a {mon.Name} de la pata y le muestra los alrededores. {note}";
    }

    /// <summary>What a stay has been worth so far, for the card: hours and the level it would reach.</summary>
    public (TimeSpan Time, ParkDaycareGrowth? Growth) Progress(ParkPokemon mon)
    {
        if (Load().Stays.FirstOrDefault(s => s.ResidentId == mon.Id) is not { } stay) return (TimeSpan.Zero, null);
        var time = DateTimeOffset.Now - stay.Since;
        var source = park.SourceOf(mon);
        return (time, source is null ? null : ParkDaycareService.Preview(source.Data, source.Format, Exp(time)));
    }

    /// <summary>Picks a resident up. The EXP goes back to the real Pokémon when allowed.</summary>
    public async Task<string> PickUpAsync(ParkPokemon mon)
    {
        var state = Load();
        if (state.Stays.FirstOrDefault(s => s.ResidentId == mon.Id) is not { } stay) return $"{mon.Name} no está en la guardería.";
        var time = DateTimeOffset.Now - stay.Since;
        var stayed = Duration(time);
        var (message, keep) = await GrowAsync(mon, stay, Exp(time), stayed);
        if (keep) return message;
        var left = Load();
        Save(left with { Stays = left.Stays.Where(s => s.ResidentId != mon.Id).ToArray(), Egg = left.Egg is { } egg && egg.Contains(mon.Id) ? null : left.Egg });
        return message;
    }

    /// <summary>Called when a resident leaves the park: its stay ends with it, nothing written.</summary>
    public void Forget(string id)
    {
        var state = Load();
        Save(state with { Stays = state.Stays.Where(s => s.ResidentId != id).ToArray(), Egg = state.Egg is { } egg && egg.Contains(id) ? null : state.Egg });
    }

    /// <summary>What it brings back, and whether it stays: its save could not be written this time, and all it learned would be lost.</summary>
    private async Task<(string Text, bool Keep)> GrowAsync(ParkPokemon mon, ParkStay stay, uint exp, string stayed)
    {
        var settings = park.Settings;
        var source = park.SourceOf(mon);
        var hello = $"Blissey trae de vuelta a {mon.Name}. Se quedó {stayed}.";
        if (source is null) return ($"{hello} Su guardado no está abierto, por lo que el tiempo que pasó aquí sigue siendo un recuerdo del parque.", false);
        var rules = ParkDaycareService.RulesFor(source.Data, source.Format);
        if (!rules.Grows) return ($"{hello} {(rules.Breeds ? "Su juego tiene una Guardería, que no entrena" : "Su juego no tiene guardería")}, así que vuelve como estaba, sólo que más feliz.", false);
        var preview = ParkDaycareService.Preview(source.Data, source.Format, exp);
        var grew = preview.LevelAfter > preview.LevelBefore ? $"del nivel {preview.LevelBefore} al {preview.LevelAfter}" : $"por {preview.ExpGained} EXP";
        if (preview.ExpGained == 0) return ($"{hello} Ya es lo más fuerte posible.", false);
        if (!WritesBack(settings)) return ($"{hello} Creció {grew} aquí. La respuesta escrita está prohibida, por lo que eso se queda en el parque.", false);
        if (stay.Fingerprint is null || stay.Fingerprint != Fingerprint(source.Data))
            return ($"{hello} Creció {grew} aquí, pero se cambió en su guardado desde que lo dejaste, por lo que la guardería lo deja en paz.", false);
        if (source.BankId is { } id)
        {
            var entry = bank.GetAll().FirstOrDefault(e => e.Id == id);
            if (entry is null || ParkDaycareService.GrowBytes(source.Data, source.Format, exp) is not { } grown) return ($"{hello} Creció {grew}, pero no se pudo actualizar su entrada de Banco.", false);
            bank.Replace(id, grown.Data, engine.TryDescribeEntity(grown.Data, entry.Info.SourceName, source.Format) ?? entry.Info);
            return ($"{hello} Creció {grew} y se actualiza su asiento de Banco.", false);
        }
        var written = await boxes.RunMutationAsync(session =>
        {
            var growth = ParkDaycareService.GrowSlot(session, source.Box, source.Slot, exp);
            return new GenerationOutcome(true, $"{mon.Name} subió al nivel {growth.LevelAfter} ​​en la guardería Poképarque.");
        }, source.Slot, refreshSlot: false, changeDescription: $"Guardería Poképark: {mon.Name} creció {grew}", action: SaveAction.EditMon);
        if (written) return ($"{hello}Creció {grew} y se actualiza su guardado.", false);
        return boxes.MayWriteLater
            ? ($"Blissey se queda con {mon.Name} por ahora: no se pudo escribir el guardado. {boxes.WhyNotSaved}", true)
            : ($"{hello} Creció {grew} aquí, pero no se pudo escribir el guardado. {boxes.WhyNotSaved}", false);
    }

    /// <summary>Whether two guests could have an egg, by their real data (false when either can't be read).</summary>
    public bool CanBreed(ParkPokemon a, ParkPokemon b) =>
        park.SourceOf(a) is { } x && park.SourceOf(b) is { } y && ParkDaycareService.CanBreed(x.Data, x.Format, y.Data, y.Format);

    /// <summary>The player takes the egg from Blissey: into the Bank when allowed, otherwise a keepsake.</summary>
    public string TakeEgg(ParkPokemon first, ParkPokemon second, Action<ParkTreasure> keepsake)
    {
        var settings = park.Settings;
        if (!WritesBack(settings) || park.SourceOf(first) is not { } a || park.SourceOf(second) is not { } b)
        {
            keepsake(new ParkTreasure($"un huevo de guardería de {first.Name} y {second.Name}", 3));
            KeepEgg(null);
            return WritesBack(settings)
                ? $"Blissey te entrega el huevo. Sus partidas guardadas no están abiertas, por lo que van en tu bolso como recuerdo."
                : $"Blissey te entrega el huevo. La respuesta escrita está prohibida, por lo que va en su bolso como recuerdo.";
        }
        if (ParkDaycareService.MakeEgg(a.Data, a.Format, b.Data, b.Format, out var why) is not { } egg)
        {
            keepsake(new ParkTreasure($"un huevo de guardería de {first.Name} y {second.Name}", 3));
            KeepEgg(null);
            return $"Blissey te entrega el huevo, pero ningún huevo legal encaja en su juego ({why}). Va en tu bolso como recuerdo.";
        }
        var info = engine.TryDescribeEntity(egg.Data, "Poképark daycare", egg.Format);
        if (info is null)
        {
            keepsake(new ParkTreasure($"un huevo de guardería de {first.Name} y {second.Name}", 3));
            KeepEgg(null);
            return "Blissey te entrega el huevo, pero no se puede leer. Va en tu bolso como recuerdo.";
        }
        BankEntry entry;
        try { entry = bank.Add(egg.Data, info); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            AppLog.Error("pokepark", "The daycare egg could not go to the Bank", error);
            return $"El huevo no pudo ir a tu banco. {ErrorText.Plain(error)} Blissey lo guarda para ti.";
        }
        KeepEgg(null);
        HomeNews.BankArrived([entry.Id]);
        return $"Blissey te entrega el huevo, calentito por el sol. Está en tu Banco, casilla {entry.Box + 1}, espacio {entry.Slot + 1}.";
    }

    private static uint Exp(TimeSpan time) => (uint)Math.Min(uint.MaxValue / 4, Math.Max(0, time.TotalHours) * ExpPerHour);

    private static string Duration(TimeSpan time) => time.TotalHours switch
    {
        < 1 => "less than an hour",
        < 2 => "about an hour",
        < 24 => $"{(int)time.TotalHours} horas",
        < 48 => "a day",
        _ => $"{(int)time.TotalDays} días"
    };

    private static string Fingerprint(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
}
