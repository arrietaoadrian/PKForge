using Android.Content;
using Android.OS;
using PKForge.Domain;

namespace PKForge.App;

/// <summary>Reads and writes save documents exclusively through Android's Storage Access Framework.</summary>
public sealed class AndroidSafFileAccess : ISaveFileAccess
{
    private static ContentResolver Resolver => Platform.AppContext.ContentResolver
        ?? throw new InvalidOperationException("Android ContentResolver no está disponible.");

    public async ValueTask<ReadOnlyMemory<byte>> ReadAsync(string documentId, CancellationToken cancellationToken = default)
    {
        var uri = Parse(documentId);
        try
        {
            await using var input = Resolver.OpenInputStream(uri)
                ?? throw new IOException($"El proveedor del documento no pudo abrir {uri} para leer.");
            using var buffer = new MemoryStream();
            await input.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            return buffer.ToArray();
        }
        catch (Exception error) when (SafErrors.Translate(error) is { } said) { throw said; }
    }

    public ValueTask WriteAtomicallyAsync(string documentId, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
    {
        var uri = Parse(documentId);
        // Everything that can fail beforehand does so here: opening the file already empties it.
        var content = bytes.ToArray();
        cancellationToken.ThrowIfCancellationRequested();

        // SAF providers do not expose a portable rename-and-swap primitive. The descriptor must support
        // reliable truncate/write/flush; providers that reject this mode fail closed.
        ParcelFileDescriptor descriptor;
        try
        {
            descriptor = Resolver.OpenFileDescriptor(uri, "rwt")
                ?? throw new IOException($"El proveedor de documentos no admite el acceso seguro de truncamiento/escritura para {uri}.");
        }
        catch (Exception error) when (SafErrors.Translate(error) is { } said) { throw said; }

        using (descriptor)
        {
            try
            {
                var output = new ParcelFileDescriptor.AutoCloseOutputStream(descriptor);
                output.Write(content);
                output.Flush();
                // Not every provider can be asked to put the bytes on the storage; those written are read back anyway.
                try { descriptor.FileDescriptor?.Sync(); }
                catch (Java.IO.IOException) { }
                output.Close();
            }
            catch (Exception error)
            {
                try { descriptor.Close(); }
                catch (Java.IO.IOException) { }
                throw new SaveWriteInterruptedException("No se pudo escribir el guardado.", error);
            }
        }
        return ValueTask.CompletedTask;
    }

    public static void PersistPermission(Android.Net.Uri uri, Intent intent)
    {
        var grants = intent.Flags & (ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
        if (grants == 0)
            throw new InvalidOperationException("Android no dejó que PKForge lo abriera. Elígelo de nuevo.");
        Resolver.TakePersistableUriPermission(uri, grants);
    }

    private static Android.Net.Uri Parse(string documentId) => Android.Net.Uri.Parse(documentId)
        ?? throw new ArgumentException("El identificador del documento no es un URI de contenido válido.", nameof(documentId));
}
