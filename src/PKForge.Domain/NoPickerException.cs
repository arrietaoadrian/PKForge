namespace PKForge.Domain;

/// <summary>Android has no file picker to open, or refuses to open it. The message is written for the player.</summary>
public sealed class NoPickerException(Exception? inner = null)
    : InvalidOperationException("PKForge no puede abrir un selector de archivos en este dispositivo. Active la aplicación Archivos en la configuración de Android.", inner);
