using System.Text.RegularExpressions;

namespace PKForge.Domain;

/// <summary>
/// Turns an exception into a sentence a player can act on. PKForge's own refusals are already
/// written for the player and pass through; what the system throws (a file that vanished, a
/// folder Android no longer lets us read, a bug) is said in plain words, never as a type name,
/// a path or a stack line. The exception itself still goes to the log.
/// </summary>
public static partial class ErrorText
{
    public const string Unexpected = "Algo salió mal. Intentar otra vez. Si sigue sucediendo, comparta los registros desde Configuración, en Ayuda.";
    public const string NoAccess = "Android ya no permite que PKForge abra este archivo. Vincula su carpeta nuevamente desde Inicio.";
    public const string Missing = "El archivo desapareció: fue movido, renombrado o eliminado. Vuelve a escanear tus juegos en Configuración.";
    public const string Storage = "El archivo no se pudo leer ni escribir. Verifique el almacenamiento y vuelva a intentarlo.";

    public static string Plain(Exception? error)
    {
        switch (error)
        {
            case null:
                return Unexpected;
            case AggregateException { InnerExceptions.Count: 1 } aggregate:
                return Plain(aggregate.InnerExceptions[0]);
            case OperationCanceledException:
                return "Canceled.";
            case UnauthorizedAccessException or System.Security.SecurityException:
                return NoAccess;
            case FileNotFoundException or DirectoryNotFoundException:
                return Missing;
            case IOException when error.GetType() == typeof(IOException) || error is EndOfStreamException:
                return Storage;
            case NullReferenceException or IndexOutOfRangeException or ArgumentOutOfRangeException or InvalidCastException
                or NotImplementedException or KeyNotFoundException or FormatException or OverflowException
                or DivideByZeroException or ObjectDisposedException or System.Text.Json.JsonException:
                return Unexpected;
        }
        return Tidy(error.Message);
    }

    /// <summary>What failed, then why. A storage error adds only what to do: the sentence before it says the rest.</summary>
    public static string After(string said, Exception? error)
    {
        var why = Plain(error);
        return why == Storage ? $"{said} Comprueba el almacenamiento y vuelve a intentarlo." : $"{said} {why}";
    }

    /// <summary>A message kept as it is unless it carries what a player cannot use (a path, a type name).</summary>
    public static string Tidy(string? message)
    {
        var text = message?.Trim() ?? "";
        if (text.Length == 0 || TypeName().IsMatch(text)) return Unexpected;
        text = PathLike().Replace(text, "the file");
        if (!text.EndsWith('.') && !text.EndsWith('!') && !text.EndsWith('?') && !text.EndsWith('…')) text += ".";
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    // "System.IO.IOException", "act=android.intent.action.VIEW", "Object reference not set to an instance of an object", "Parameter 'x'".
    [GeneratedRegex(@"\b(Sistema|Microsoft|[Jj]ava|[Aa]ndroid)\.[A-Za-z.]+|Excepción\b|instancia de un objeto|Parámetro '|0x[0-9A-Fa-f]{4,}")]
    private static partial Regex TypeName();

    // content://…, /storage/…, /data/…, C:\… — a location the player never needs to read.
    [GeneratedRegex(@"(content://\S+|(?<![\w.])/(storage|sdcard|data|mnt|tmp|Users)/\S+|[A-Za-z]:\\\S+)")]
    private static partial Regex PathLike();
}
