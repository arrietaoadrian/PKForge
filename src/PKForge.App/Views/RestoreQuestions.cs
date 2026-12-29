using PKForge.App.Services;
using PKForge.App.ViewModels;
using PKForge.Domain;

namespace PKForge.App.Views;

/// <summary>What is asked before a restore, wherever it is started from.</summary>
internal static class RestoreQuestions
{
    /// <summary>For the save that is open.</summary>
    public static async Task<bool> ConfirmAsync(Grid host, BackupHistoryViewModel points, BackupInfo backup)
    {
        if (points.CanRestore) return await ConfirmAsync(host, backup, () => points.CheckResurrectionAsync(backup));
        await PadMenu.ShowAsync(host, "Restore", "Open the save first.", "OK");
        return false;
    }

    /// <param name="check">Hardcore mode's comparison of the point with the save as it is now.</param>
    /// <param name="undone">What the restore undoes, then what it keeps.</param>
    /// <param name="team">The team at that point, shown with the question in touch mode.</param>
    public static Task<bool> ConfirmAsync(Grid host, BackupInfo backup, Func<Task<RestoreResurrection?>> check, string? undone = null, string? moment = null,
        IReadOnlyList<RestoreMember>? team = null, ISpriteService? sprites = null)
    {
        var when = moment ?? RestorePoints.When(backup.CreatedUtc, DateTimeOffset.Now);
        var told = undone ?? "Everything done since then is undone.";
        Task<bool> Ask() => TouchMode.On ? TouchAsk() : PadMenu.ConfirmAsync(host, $"¿Volver a {when}?", told, "Go back");
        Task<bool> TouchAsk()
        {
            // For the fingers "back" is the plate in the corner.
            if (when.StartsWith("Today", StringComparison.Ordinal) || when.StartsWith("Yesterday", StringComparison.Ordinal)) when = char.ToLowerInvariant(when[0]) + when[1..];
            var end = told.IndexOf(". ", StringComparison.Ordinal);
            var (lost, kept) = end < 0 ? (told, "") : (told[..(end + 1)], told[(end + 2)..]);
            return RestoreAsk.ShowAsync(host, $"¿Restaurar a {when}?", lost, kept, team, sprites);
        }
        return HardcoreMode.IsOn ? ConfirmHardcoreAsync(host, check, Ask) : Ask();
    }

    /// <summary>
    /// Hardcore restores can duplicate: a Pokémon moved to the Bank or another game since the
    /// restore point would exist again in this save. The Pokémon that would reappear are
    /// named, and the safe choice (Cancel) is the default cursor.
    /// </summary>
    private static async Task<bool> ConfirmHardcoreAsync(Grid host, Func<Task<RestoreResurrection?>> compare, Func<Task<bool>> ask)
    {
        const string Cancel = "Cancel (keep current save)";
        const string Anyway = "Restore anyway";
        var check = await compare();
        if (check is { IsSafe: true }) return await ask();

        string message;
        if (check is null)
        {
            message = "PKForge no puede decir qué trae esta restauración. " +
                "Un Pokémon que hayas movido al Banco o a otro juego desde entonces existiría dos veces.";
        }
        else
        {
            var names = string.Join(", ", check.Reappearing.Take(6).Select(Describe));
            if (check.Reappearing.Count > 6) names += $" y {check.Reappearing.Count - 6} más";
            var where = new List<string>();
            if (check.InBank > 0) where.Add($"{check.InBank} ahora en el banco");
            if (check.Elsewhere > 0) where.Add($"{check.Elsewhere} enviado a otro juego o liberado");
            message = $"{names} dejó este guardado después de este punto ({string.Join(", ", where)}) y volvería. " +
                (check.Reappearing.Count == 1
                    ? "Si todavía lo tienes en otro lugar, existiría dos veces. Libere esa copia usted mismo."
                    : "Si todavía los tienes en otro lugar, existirían dos veces. Libere esas copias usted mismo.");
        }

        var choice = await PadMenu.ShowAsync(host, "Duplication risk", message, Cancel, Anyway);
        return choice == Anyway;
    }

    private static string Describe(SlotSummary slot)
    {
        var name = slot.Nickname ?? $"#{slot.Species:000}";
        if (slot.IsEgg) name = $"Huevo #{slot.Species:000}";
        return slot.IsShiny ? $"{name} (variocolor)" : name;
    }
}
