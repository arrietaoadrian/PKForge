using PKForge.App.Views;
using PKForge.Domain;

namespace PKForge.App.Services;

/// <summary>"Save .pk files" with a PKForge folder set: its Exports/ is offered first, another
/// folder stays one choice away.</summary>
public static class PkforgeFolderExports
{
    /// <summary>The status line when the files went to Exports/ (empty when the player backed
    /// out); null when no PKForge folder is set or another folder was asked for, and the usual
    /// folder picker should run.</summary>
    public static async Task<string?> TryAsync(Grid host, string label, Func<IReadOnlyList<PkFile>> files)
    {
        var mirror = IPlatformApplication.Current?.Services.GetService<PkforgeFolder>();
        if (mirror?.Folder is not { } folder) return null;
        var here = $"{folder.DisplayName} › Exportaciones";
        var choice = await PadMenu.ShowAsync(host, "Save .pk files", $"¿Dónde deberían ir los archivos de {label}?", here, "Another folder…");
        if (choice != here) return choice is null ? "" : null;
        var overlay = LoadingOverlay.Show(host, "Saving .pk files…", $"Escribiendo a {here}.");
        try
        {
            var batch = await Task.Run(files);
            var written = await Task.Run(() => mirror.ExportAsync(batch, $"{DateTime.Now:yyyy-MM-dd HHmm} - {label}"));
            return $"{written} archivo{(written == 1 ? "" : "s")} .pk de {label} guardado en {here}.";
        }
        catch (Exception error)
        {
            AppLog.Error("folder", "Saving .pk files to the PKForge folder failed", error);
            return $"Error al guardar. {Domain.ErrorText.Plain(error)}";
        }
        finally
        {
            overlay.Close();
        }
    }
}
