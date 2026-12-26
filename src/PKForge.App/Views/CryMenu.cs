using PKForge.App.Services;
using PKForge.Domain;

namespace PKForge.App.Views;

/// <summary>
/// Pokémon cries: on or off, which set (the save's own era, or always the latest or the legacy
/// cries), how loud, whether resting the cursor on a Pokémon plays one, and the offline sets.
/// </summary>
public static class CryMenu
{
    public static string Describe(CryService cries) => !cries.Enabled ? "Off" : cries.Style switch
    {
        CryStyle.Latest => "Recientes",
        CryStyle.Legacy => "Clásicos",
        _ => "Por juego",
    };

    public static async Task ShowAsync(Grid host, Action<string> status)
    {
        var cries = IPlatformApplication.Current?.Services.GetService<CryService>();
        if (cries is null) return;
        var start = 0;
        while (true)
        {
            var size = CryService.CacheSize();
            var latest = CryService.CountCached(false);
            var legacy = CryService.CountCached(true);
            var latestTotal = PokemonCries.All(false).Count();
            var legacyTotal = PokemonCries.All(true).Count();
            PadOption[] options =
            [
                new(cries.Enabled ? "Gritos: ACTIVADOS" : "Gritos: DESACTIVADOS", IconPath: "music"),
                new($"Que llora: {StyleName(cries.Style)}", IconPath: "generation", Detail: StyleDetail(cries.Style)),
                new($"Volumen: {cries.Volume}%", IconPath: "music"),
                new(cries.WhileBrowsing ? "While browsing: ON" : "While browsing: OFF", IconPath: "pokedex",
                    Detail: "When the cursor rests on a Pokémon."),
                new("Hear a cry", IconPath: "play", Detail: "A random Pokémon."),
                new($"Descargar todos los últimos gritos ({PokemonCries.SizeHint(false)})", IconPath: "download",
                    Detail: latest >= latestTotal ? "All on this device." : $"{latest} de {latestTotal} en este dispositivo."),
                new($"Descargar todos los gritos heredados ({PokemonCries.SizeHint(true)})", IconPath: "download",
                    Detail: legacy >= legacyTotal ? "All on this device." : $"{legacy} de {legacyTotal} en este dispositivo."),
                new(size > 0 ? $"Eliminar gritos descargados ({Megabytes(size)})" : "-", IconPath: "delete",
                    Detail: null),
            ];
            var choice = await PadMenu.ShowAtAsync(host, "Pokémon cries",
                "Each cry downloads the first time you hear it.",
                start, options);
            if (choice is null) return;
            start = Math.Max(0, Array.FindIndex(options, o => o.Label == choice));
            switch (choice)
            {
                case var c when c.StartsWith("Cries: ", StringComparison.Ordinal):
                    cries.Enabled = !cries.Enabled;
                    if (!cries.Enabled) cries.Stop();
                    break;
                case var c when c.StartsWith("Which cries: ", StringComparison.Ordinal):
                    await PickStyleAsync(host, cries);
                    break;
                case var c when c.StartsWith("Volume: ", StringComparison.Ordinal):
                    await VolumeAsync(host, cries);
                    break;
                case var c when c.StartsWith("While browsing: ", StringComparison.Ordinal):
                    cries.WhileBrowsing = !cries.WhileBrowsing;
                    break;
                case "Hear a cry":
                    if (!cries.Enabled) { status("Los gritos están desactivados."); break; }
                    cries.Play(Random.Shared.Next(1, PokemonCries.LatestSpecies + 1), 0, 0);
                    break;
                case var c when c.StartsWith("Download all ", StringComparison.Ordinal):
                    await DownloadAllAsync(host, cries, c.Contains("legacy", StringComparison.Ordinal), status);
                    break;
                case var c when c.StartsWith("Delete downloaded cries", StringComparison.Ordinal):
                    await DeleteAsync(host, cries, status);
                    break;
            }
        }
    }

    /// <summary>The cries kept on this device: whole sets to download, and the way to delete them.</summary>
    internal static async Task DownloadsAsync(Grid host, CryService cries, Action<string> status)
    {
        while (true)
        {
            PadOption Whole(bool legacy)
            {
                var (here, all) = (CryService.CountCached(legacy), PokemonCries.All(legacy).Count());
                return new($"Descargar todos los {(legacy ? "heredado" : "más reciente")} gritos ({PokemonCries.SizeHint(legacy)})", IconPath: "download",
                    Detail: here >= all ? "All on this device." : $"{here} de {all} en este dispositivo.");
            }
            var size = CryService.CacheSize();
            List<PadOption> options = [Whole(false), Whole(true)];
            if (size > 0) options.Add(new($"Eliminar gritos descargados ({Megabytes(size)})", IconPath: "delete"));
            var choice = await PadMenu.ShowAsync(host, "Cry downloads", "Each cry downloads the first time you hear it.", [.. options]);
            if (choice is null) return;
            if (choice.StartsWith("Download all ", StringComparison.Ordinal)) await DownloadAllAsync(host, cries, choice.Contains("legacy", StringComparison.Ordinal), status);
            else await DeleteAsync(host, cries, status);
        }
    }

    private static async Task DeleteAsync(Grid host, CryService cries, Action<string> status)
    {
        if (!await PadMenu.ConfirmAsync(host, "Delete downloaded cries?", "They download again when you hear them.", "Delete")) return;
        cries.ClearCache();
        status("Downloaded cries deleted.");
    }

    private static string StyleName(CryStyle style) => style switch
    {
        CryStyle.Latest => "Recientes",
        CryStyle.Legacy => "Clásicos",
        _ => "Por juego",
    };

    private static string StyleDetail(CryStyle style) => style switch
    {
        CryStyle.Latest => "Desde X e Y.",
        CryStyle.Legacy => "Generaciones 1 a 5.",
        _ => "Clásicos en partidas de generación 1 a 5 y recientes en el resto.",
    };

    private static async Task PickStyleAsync(Grid host, CryService cries)
    {
        CryStyle[] styles = [CryStyle.Auto, CryStyle.Latest, CryStyle.Legacy];
        var options = styles.Select(s => new PadOption(StyleName(s), IconPath: s == cries.Style ? "legal" : "generation", Detail: StyleDetail(s))).ToArray();
        var choice = await PadMenu.ShowAtAsync(host, "Which cries", null, Array.IndexOf(styles, cries.Style), options);
        if (choice is null) return;
        cries.Style = styles.First(s => StyleName(s) == choice);
    }

    // Steps of 10, heard at once (a cry plays at each pick); B goes back.
    private static async Task VolumeAsync(Grid host, CryService cries)
    {
        var steps = Enumerable.Range(0, 100 / MusicPlaces.VolumeStep + 1).Select(i => 100 - i * MusicPlaces.VolumeStep).ToArray();
        while (true)
        {
            var current = MusicPlaces.StepVolume(cries.Volume, 0);
            var options = steps.Select(v => new PadOption($"{v}%", IconPath: v == current ? "legal" : "music",
                Detail: v == 0 ? "Silent." : null)).ToArray();
            var choice = await PadMenu.ShowAtAsync(host, "Cry volume", "", Array.IndexOf(steps, current), options);
            if (choice is null || !int.TryParse(choice.TrimEnd('%'), out var volume)) return;
            cries.Volume = volume;
            if (cries.Enabled) cries.Play(25, 0, 0);
        }
    }

    private static async Task DownloadAllAsync(Grid host, CryService cries, bool legacy, Action<string> status)
    {
        var overlay = LoadingOverlay.Show(host, legacy ? "Legacy cries" : "Latest cries", null);
        try
        {
            var missing = await cries.DownloadAllAsync(legacy, new Progress<(int Done, int Total)>(p => overlay.Report(p.Done, p.Total)), overlay.Cancellation.Token);
            status(missing == 0 ? $"Cada {(legacy ? "heredado" : "más reciente")} llanto está en este dispositivo." : $"No se pudieron descargar {missing} gritos: inténtalo de nuevo más tarde.");
        }
        catch (OperationCanceledException)
        {
            status("Download stopped; what was fetched stays.");
        }
        finally
        {
            overlay.Close();
        }
    }

    private static string Megabytes(long bytes) => bytes < 1024 * 1024 ? $"{bytes / 1024} KB" : $"{bytes / (1024.0 * 1024):0.0} megabytes";
}
