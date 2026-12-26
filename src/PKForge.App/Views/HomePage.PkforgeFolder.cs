using PKForge.App.Services;
using PKForge.Domain;

namespace PKForge.App.Views;

// Settings › Games and folders › PKForge folder: the folder that mirrors PKForge's data.
public sealed partial class HomePage
{
    private const string FolderTitle = "PKForge folder";

    private static PkforgeFolder? Mirror => IPlatformApplication.Current?.Services.GetService<PkforgeFolder>();

    private (PadOption, Func<Task<bool>>) PkforgeFolderRow()
    {
        var folder = Mirror?.Folder;
        return folder is null
            ? (new PadOption("PKForge folder: Choose…", IconPath: "sdcard",
                Detail: "A synced copy of your Bank, photos and saves."), Stay(ChoosePkforgeFolderAsync))
            : (new PadOption($"Carpeta PKForge: {folder.DisplayName}", IconPath: "sdcard", Detail: LastSyncLine()), Stay(ShowPkforgeFolderAsync));
    }

    private static string LastSyncLine()
    {
        if (Mirror is not { } mirror) return "";
        if (mirror.IsSyncing) return "Syncing…";
        return mirror.LastReport is { } last
            ? $"{(last.Error is null ? "Sincronizado" : "Intentado")} {last.FinishedUtc.ToLocalTime():MMM d, HH:mm}: {last.Summary}"
            : "Not synced yet";
    }

    private async Task ChoosePkforgeFolderAsync()
    {
        if (Mirror is not { } mirror) return;
        var go = await PadMenu.ShowAsync(_hostGrid, FolderTitle,
            "PKForge guarda una copia de sus datos allí, sincronizada en ambos sentidos:\n"
            + "• Banco: una carpeta por caja. Coloque un archivo .pk en uno para depositarlo.\n"
            + "• Álbum: tus fotos del Poképarque.\n• Guarda: sus puntos de restauración anclados como archivos .sav.\n• Elementos: sus elementos preestablecidos.\n• Exportaciones: adónde van las exportaciones .pk y los archivos de datos.",
            "Choose a folder", "Not now");
        if (go != "Choose a folder") return;
        await PickPkforgeFolderAsync(mirror);
    }

    private async Task PickPkforgeFolderAsync(PkforgeFolder mirror)
    {
        var picker = IPlatformApplication.Current?.Services.GetService<IFolderPicker>();
        if (picker is null) return;
        PickedFolder? picked;
        try { picked = await picker.PickFolderAsync(); }
        catch (InvalidOperationException error)
        {
            AppLog.Error("folder", "The PKForge folder could not be asked for", error);
            _toast.Show(ErrorText.Plain(error));
            return;
        }
        if (picked is null) return;
        mirror.Use(picked);
        AppLog.Info("folder", $"El jugador configuró la carpeta PKForge en {picked.DisplayName}");
        await SyncPkforgeFolderAsync(mirror);
    }

    private Task<bool> ShowPkforgeFolderAsync() => ShowSectionAsync(FolderTitle, () =>
    {
        var mirror = Mirror!;
        var folder = mirror.Folder;
        if (folder is null) return [];
        var held = PkforgeFolder.RecentlyRemoved.List().Count;
        var last = mirror.LastReport;
        var rows = new List<(PadOption, Func<Task<bool>>)>
        {
            (new("Sync now", IconPath: "refresh", Detail: LastSyncLine()), Stay(() => SyncPkforgeFolderAsync(mirror))),
        };
        if (last is { } report && (report.Conflicts.Count > 0 || report.LeftAlone.Count > 0 || report.Error is not null))
            rows.Add((new("Last sync details", IconPath: "report", Detail: $"{Words.Count(report.Conflicts.Count, "conflicto")}, {Words.Count(report.LeftAlone.Count, "archivo")} se queda solo"),
                Stay(() => ShowSyncDetailsAsync(report))));
        if (held > 0)
            rows.Add((new($"Eliminado recientemente ({held})", IconPath: "history", Detail: "Kept 30 days."),
                Stay(ShowRecentlyRemovedAsync)));
        rows.Add((new("Change folder", IconPath: "sdcard", Detail: $"Ahora: {folder.DisplayName}"),
            Leave(() => PickPkforgeFolderAsync(mirror))));
        rows.Add((new("Stop syncing", IconPath: "unlink", Detail: "Both copies stay."), Leave(async () =>
        {
            if (await PadMenu.ConfirmAsync(_hostGrid, "Stop syncing?",
                    $"{folder.DisplayName} ya no está actualizado. Ambas copias se quedan.", "Stop syncing"))
                mirror.Stop();
        })));
        return [.. rows];
    });

    private async Task SyncPkforgeFolderAsync(PkforgeFolder mirror)
    {
        var overlay = LoadingOverlay.Show(_hostGrid, "Syncing the PKForge folder…", mirror.Folder?.DisplayName ?? "");
        PkforgeFolder.Stored? report;
        try { report = await mirror.SyncNowAsync(); }
        finally { overlay.Close(); }
        if (report is null) return;
        _viewModel.Status = report.Summary;
        if (report.Error is not null || report.Conflicts.Count > 0 || report.LeftAlone.Count > 0)
            await ShowSyncDetailsAsync(report);
    }

    private async Task ShowSyncDetailsAsync(PkforgeFolder.Stored report)
    {
        var lines = new List<string> { report.Summary };
        if (report is { Error: not null, NotReady: false })
            lines.Add("Choose the folder again from Change folder.");
        if (report.Conflicts.Count > 0)
        {
            lines.Add("\nModificado en ambos lugares (la versión de la carpeta se mantuvo como \"(conflicto...)\"):");
            lines.AddRange(report.Conflicts.Take(8).Select(c => "• " + c));
        }
        if (report.LeftAlone.Count > 0)
        {
            lines.Add("\nDejados como están en la carpeta:");
            lines.AddRange(report.LeftAlone.Take(8).Select(c => "• " + c));
            if (report.LeftAlone.Count > 8) lines.Add($"…y {report.LeftAlone.Count - 8} más (en registros compartidos).");
        }
        await PadMenu.ShowAsync(_hostGrid, "PKForge folder sync", string.Join("\n", lines), "OK");
    }

    private async Task ShowRecentlyRemovedAsync()
    {
        var bank = IPlatformApplication.Current?.Services.GetService<IBankService>();
        if (bank is null) return;
        while (true)
        {
            var items = PkforgeFolder.RecentlyRemoved.List();
            if (items.Count == 0) return;
            var options = items.Take(40).Select(item => new PadOption(
                Path.GetFileName(item.FolderPath), IconPath: item.Info is null ? "file" : "box",
                Detail: $"Se eliminó {item.RemovedUtc.ToLocalTime():MMM d, HH:mm} de {Path.GetDirectoryName(item.FolderPath)?.Replace('\\', '/')}")).ToList();
            options.Insert(0, new PadOption($"Devolver todo {items.Count}", IconPath: "import"));
            var choice = await PadMenu.ShowAsync(_hostGrid, "Recently removed", "Each is kept 30 days.", [.. options]);
            if (choice is null) return;
            var picked = choice.StartsWith("Put all ") ? items : items.Where(i => Path.GetFileName(i.FolderPath) == choice).Take(1).ToList();
            var restored = 0;
            foreach (var item in picked)
            {
                try
                {
                    PkforgeFolder.RecentlyRemoved.Restore(item, bank);
                    restored++;
                }
                catch (Exception error) when (error is IOException or InvalidOperationException)
                {
                    AppLog.Error("folder", $"Error al restaurar {item.FolderPath}", error);
                }
            }
            _viewModel.Status = $"{restored} volver a colocar.";
            Mirror?.RequestSync(TimeSpan.FromSeconds(1));
        }
    }
}
