using Android.Provider;
using PKForge.Domain;
using PKForge.Infrastructure;
using AndroidUri = Android.Net.Uri;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PKForge.App;

/// <summary>
/// Walks a granted SAF tree looking for parseable Pokémon saves. File-name filters are only a
/// pre-filter; every candidate's bytes must pass engine validation before being reported.
/// </summary>
public sealed class AndroidEmulatorScanner(ISaveEngine engine) : IEmulatorDetectionService
{
    private const int EdenMaxDepth = 8;

    private sealed class ScanState
    {
        public int FilesSeen;
        /// <summary>The emulator this root was linked for; decides which folders are pruned.</summary>
        public EmulatorKind Kind;
        /// <summary>Names in the folder currently being walked, for ROM-name hints.</summary>
        public IReadOnlyList<string>? Siblings;
        /// <summary>The linked folder's document id: a save's path is judged from here down.</summary>
        public string RootDocId = "";
        /// <summary>The saves read so far: a folder that fails half way keeps them.</summary>
        public readonly List<DetectedSave> Found = [];
        public readonly List<string> Rejected = [];
        public readonly List<string> Diagnostics = [];

        public void Trace(string message)
        {
            const int maxLines = 2000;
            if (Diagnostics.Count < maxLines)
                Diagnostics.Add(message);
            else if (Diagnostics.Count == maxLines)
                Diagnostics.Add("DIAGNÓSTICOS TRUNCADOS después de 2000 líneas");
        }
    }

    public ValueTask<EmulatorScanResult> ScanAsync(string treeId, EmulatorKind kind, CancellationToken cancellationToken = default)
    {
        return new ValueTask<EmulatorScanResult>(Task.Run(() =>
            ScanCore(treeId, kind, cancellationToken), cancellationToken));
    }

    private EmulatorScanResult ScanCore(
        string treeId, EmulatorKind kind, CancellationToken cancellationToken)
    {
        if (kind == EmulatorKind.LinkedFile)
            return ScanLinkedFile(treeId);
        var treeUri = AndroidUri.Parse(treeId) ?? throw new ArgumentException("URI de árbol no válido.", nameof(treeId));
        var rootDocId = DocumentsContract.GetTreeDocumentId(treeUri)
            ?? throw new InvalidOperationException("Android no le dio a PKForge esta carpeta. Elígelo de nuevo.");
        var state = new ScanState { Kind = kind, RootDocId = rootDocId };
        state.Trace($"Escáner={nameof(AndroidEmulatorScanner)} tipo={kind}");
        state.Trace($"TreeUri={treeUri}");
        state.Trace($"RootDocId={rootDocId}");
        var found = state.Found;
        try
        {
            found = kind switch
            {
                EmulatorKind.RetroArch or EmulatorKind.MelonDS or EmulatorKind.Linkboy or
                EmulatorKind.DraStic or EmulatorKind.PizzaBoyGba or EmulatorKind.PizzaBoyGbc or EmulatorKind.Dolphin or
                EmulatorKind.MyBoy or EmulatorKind.MyOldBoy or EmulatorKind.PokeDaisy =>
                    ScanFlatFolder(treeUri, rootDocId, kind, cancellationToken, state),
                EmulatorKind.Eden => ScanEden(treeUri, rootDocId, cancellationToken, state),
                EmulatorKind.PeanutsNative => ScanPeanuts(treeUri, rootDocId, cancellationToken, state),
                EmulatorKind.Azahar or EmulatorKind.CitraMmj => ScanThreeDs(treeUri, rootDocId, kind, cancellationToken, state),
                _ => [],
            };
        }
        catch (Exception error)
        {
            if (error is OperationCanceledException)
                throw;
            state.Trace($"EXCEPCIÓN DE ESCANEO {error}");
        }
        state.Trace($"Archivos completos del escáner={state.FilesSeen} guardados={found.Count} rechazados={state.Rejected.Count}");
        ScanCache.Flush();
        return new EmulatorScanResult(found, state.FilesSeen,
            [.. state.Rejected], [.. state.Diagnostics]);
    }

    /// <summary>
    /// A single linked save file (#37): read through its persisted document grant and
    /// described like any scanned save. A file that is gone or no longer readable is
    /// reported as rejected and stays linked, so it comes back when it is readable again.
    /// </summary>
    private EmulatorScanResult ScanLinkedFile(string documentId)
    {
        var state = new ScanState { Kind = EmulatorKind.LinkedFile };
        state.Trace($"Escáner={nameof(AndroidEmulatorScanner)} tipo={EmulatorKind.LinkedFile}");
        state.Trace($"DocumentUri={documentId}");
        var found = new List<DetectedSave>();
        string name = "Pokémon guardados";
        try
        {
            var uri = AndroidUri.Parse(documentId) ?? throw new ArgumentException("URI de documento no válido.", nameof(documentId));
            var resolver = Platform.AppContext.ContentResolver ?? throw new InvalidOperationException("Sin resolución de contenido.");
            DateTimeOffset? modified = null;
            var cursor = resolver.Query(uri, [IOpenableColumns.DisplayName, DocumentsContract.Document.ColumnLastModified], null, null, null);
            try
            {
                if (cursor is not null && cursor.MoveToFirst())
                {
                    var nameIndex = cursor.GetColumnIndex(IOpenableColumns.DisplayName);
                    if (nameIndex >= 0 && cursor.GetString(nameIndex) is { Length: > 0 } shown) name = shown;
                    var modifiedIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnLastModified);
                    if (modifiedIndex >= 0 && !cursor.IsNull(modifiedIndex) && cursor.GetLong(modifiedIndex) is > 0 and var modifiedMs)
                        modified = DateTimeOffset.FromUnixTimeMilliseconds(modifiedMs);
                }
            }
            finally
            {
                ContentCursors.Release(cursor);
            }
            state.FilesSeen = 1;
            // The name is part of the key: a file renamed in place takes its label from its new name.
            var cacheKey = documentId + "#" + EmulatorKind.LinkedFile + "#" + name;
            var modifiedTicks = modified?.UtcTicks ?? 0;
            if (ScanCache.TryGet(cacheKey, modifiedTicks, out var cached) && cached is not null)
            {
                state.Trace($"EN CACHÉ {cached.GameLabel}");
                found.Add(cached);
                return new EmulatorScanResult(found, state.FilesSeen, [], [.. state.Diagnostics]);
            }
            using var stream = resolver.OpenInputStream(uri) ?? throw new IOException("El proveedor del documento no devolvió ninguna secuencia.");
            const long maxSaveBytes = 32 * 1024 * 1024;
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
            {
                buffer.Write(chunk, 0, read);
                if (buffer.Length > maxSaveBytes) throw new IOException($"mayor que {maxSaveBytes} bytes");
            }
            var description = engine.TryDescribe(buffer.ToArray(), name);
            if (description is null)
            {
                state.Trace($"ANALIZADOR RECHAZADO: {engine.DescribeRejection(buffer.ToArray()) ?? "ISaveEngine.TryDescribe returned null"}");
                state.Rejected.Add(name);
            }
            else
            {
                var guess = SaveIdentityRules.Guess(description.GameName, description.Generation, name, null, name);
                state.Trace($"ANALIZADOR ACEPTADO juego={description.GameName} generación={description.Generation} etiqueta={guess.Label}");
                var save = new DetectedSave(documentId, name, guess.Label, EmulatorKind.LinkedFile,
                    RequiresExtraCare: false, modified, description.Generation, description.TrainerName,
                    description.PlayTime, guess, Language: description.Language, TrainerId: description.TrainerId, Dex: description.Dex, Lead: description.Lead);
                // Only a save is remembered: a file caught in the middle of a write is read again.
                ScanCache.Store(cacheKey, modifiedTicks, save);
                ScanCache.Flush();
                found.Add(save);
            }
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            state.Trace($"ARCHIVO VINCULADO ILEGIBLE {error.Message}");
            state.Rejected.Add($"{name} (archivo vinculado no legible: {error.Message})");
        }
        return new EmulatorScanResult(found, state.FilesSeen, [.. state.Rejected], [.. state.Diagnostics]);
    }

    /// <summary>Emulator folders whose contents can never be saves - pruned so a whole-RetroArch grant stays fast.</summary>
    private static readonly HashSet<string> PrunedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "assets", "autoconfig", "cheats", "config", "cores", "database", "downloads", "filters",
        "info", "logs", "overlays", "playlists", "remaps", "screenshots", "shaders", "states",
        "system", "thumbnails", "cache", "temp", "roms", "shader_cache",
    };

    // RetroArch keeps ROMs apart from its saves folder, so skipping "roms" keeps a whole-folder
    // grant fast. Standalone emulators (melonDS, DraStic, Pizza Boy...) save beside the ROM.
    private static bool IsPruned(string parentDocId, string folder, EmulatorKind kind) =>
        (PrunedDirectories.Contains(folder)
            && (kind == EmulatorKind.RetroArch || !string.Equals(folder, "roms", StringComparison.OrdinalIgnoreCase)))
        || (kind == EmulatorKind.Dolphin && EmulatorSaveHeuristics.IsOtherWiiTitle(parentDocId, folder));

    /// <summary>
    /// Battery saves and GCI files can be nested: RetroArch uses per-core folders,
    /// DraStic uses backup/, and Dolphin uses GC/&lt;region&gt;/Card A or Card B,
    /// and Wii/title/00010000/&lt;game&gt;/data/GeniusPbr for Battle Revolution.
    /// Prefer the emulator's save subtrees when its whole data folder was granted.
    /// Direct save-folder grants and custom locations are also supported.
    /// </summary>
    private List<DetectedSave> ScanFlatFolder(AndroidUri treeUri, string rootDocId, EmulatorKind kind,
        CancellationToken cancellationToken, ScanState state)
    {
        const int maxDepth = 8;
        var results = state.Found;
        void OnFile(ChildDocument child)
        {
            state.FilesSeen++;
            if (kind == EmulatorKind.Dolphin && EmulatorSaveHeuristics.IsDolphinMemoryCard(child.Name))
            {
                state.Rejected.Add($"{child.Name}: exporte Colosseum/XD como GCI con el Administrador de tarjetas de memoria de Dolphin o use la carpeta GCI para la ranura para tarjetas.");
                state.Trace($"TARJETA DE MEMORIA SIN PROCESAR {child.Name}: se requiere exportación GCI individual");
                return;
            }
            if (!EmulatorSaveHeuristics.IsCandidateFileName(child.Name, kind)) return;
            if (TryDetect(treeUri, child, kind, gameLabel: child.Name, state: state) is { } save)
            {
                results.Add(save);
            }
            else
                state.Rejected.Add(child.Name);
        }

        var rootChildren = ListChildren(treeUri, rootDocId);
        string[] preferredFolders = kind switch
        {
            EmulatorKind.Dolphin => ["GC", "Wii"],
            EmulatorKind.DraStic => ["backup"],
            EmulatorKind.PizzaBoyGba or EmulatorKind.PizzaBoyGbc or EmulatorKind.MyBoy or EmulatorKind.MyOldBoy => ["save", "saves"],
            _ => ["saves"],
        };
        var savesDirs = rootChildren.Where(x => x.IsDirectory && preferredFolders.Contains(x.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
        if (savesDirs.Length > 0)
        {
            state.Siblings = rootChildren.Where(x => !x.IsDirectory).Select(x => x.Name).ToArray();
            foreach (var file in rootChildren.Where(x => !x.IsDirectory))
                OnFile(file);
            foreach (var savesDir in savesDirs)
                FindFilesRecursive(treeUri, savesDir.DocId, maxDepth, cancellationToken, OnFile, state);
        }
        else
        {
            FindFilesRecursive(treeUri, rootDocId, maxDepth, cancellationToken, OnFile, state);
        }
        return results;
    }

    /// <summary>
    /// Eden (Switch): saves are files named "main" (or "*.bin" for BDSP) under nand/user/save/…
    /// The user may have granted the files root, nand/, or user/ - try each prefix.
    /// </summary>
    private List<DetectedSave> ScanEden(AndroidUri treeUri, string rootDocId, CancellationToken cancellationToken,
        ScanState state)
    {
        string[][] prefixes = [["nand", "user", "save"], ["user", "save"], ["save"]];
        string? saveDirDocId = null;
        foreach (var prefix in prefixes)
        {
            state.Trace($"Probando el prefijo Eden {string.Join('/', prefix)}");
            saveDirDocId = NavigatePath(treeUri, rootDocId, prefix, state.Trace);
            state.Trace(saveDirDocId is null ? "Prefijo no encontrado" : $"Guardar raíz encontrada: {saveDirDocId}");
            if (saveDirDocId is not null)
                break;
        }
        if (saveDirDocId is null)
        {
            state.Trace("FALLA DE EDEN: nada de nand/user/save, user/save o save existe bajo la raíz otorgada");
            return [];
        }

        var results = state.Found;
        FindFilesRecursive(treeUri, saveDirDocId, EdenMaxDepth, cancellationToken, child =>
        {
            state.FilesSeen++;
            if (!EmulatorSaveHeuristics.IsEdenSaveFileName(child.Name))
            {
                state.Trace($"SALTAR nombre de archivo={child.Name} docId={child.DocId}");
                return;
            }
            state.Trace($"CANDIDATO nombre={child.Name} modificado={child.LastModified?.ToString("O") ?? "unknown"} docId={child.DocId}");
            var label = EmulatorSaveHeuristics.GuessSwitchGameLabel(child.DocId);
            if (TryDetect(treeUri, child, EmulatorKind.Eden, label, state) is { } save)
            {
                results.Add(save);
            }
            else
                state.Rejected.Add(child.Name);
        }, state, diagnostic: true);
        return results;
    }

    /// <summary>Peanuts Native (Switch): one folder per game and user, the save's files directly in it (see <see cref="PeanutsSaveLayout"/>).</summary>
    private List<DetectedSave> ScanPeanuts(AndroidUri treeUri, string rootDocId, CancellationToken cancellationToken,
        ScanState state)
    {
        var results = state.Found;
        IEnumerable<TreeEntry<ChildDocument>> List(ChildDocument doc) =>
            ListChildren(treeUri, doc.DocId).Select(x => new TreeEntry<ChildDocument>(x.Name, x.IsDirectory, x));
        var root = new ChildDocument(rootDocId, ThreeDsSaveLayout.LastSegment(rootDocId), true, null);
        foreach (var file in PeanutsSaveLayout.FindSaves(root, List, state.Trace, cancellationToken))
        {
            state.FilesSeen++;
            var label = EmulatorSaveHeuristics.GuessSwitchGameLabel(file.DocId);
            if (TryDetect(treeUri, file, EmulatorKind.PeanutsNative, label, state) is { } save)
                results.Add(save);
            else
                state.Rejected.Add(file.Name);
        }
        return results;
    }

    /// <summary>
    /// Citra-family 3DS (Azahar, Lime3DS, Citra MMJ): sdmc/Nintendo 3DS/&lt;ID0&gt;/&lt;ID1&gt;/title/00040000/&lt;game&gt;/data/00000001/main,
    /// with the root resolved from whichever level the user granted (see <see cref="ThreeDsSaveLayout"/>).
    /// </summary>
    private List<DetectedSave> ScanThreeDs(AndroidUri treeUri, string rootDocId, EmulatorKind kind,
        CancellationToken cancellationToken, ScanState state)
    {
        var results = state.Found;
        IEnumerable<TreeEntry<ChildDocument>> List(ChildDocument doc) =>
            ListChildren(treeUri, doc.DocId).Select(x => new TreeEntry<ChildDocument>(x.Name, x.IsDirectory, x));
        var rootName = ThreeDsSaveLayout.LastSegment(rootDocId);
        var root = new ChildDocument(rootDocId, rootName, true, null);
        foreach (var hit in ThreeDsSaveLayout.FindMainSaves(root, rootName, List, state.Trace, cancellationToken))
        {
            state.FilesSeen++;
            var main = hit.File;
            if (TryDetect(treeUri, main, kind, gameLabel: $"Guardar 3DS ({hit.TitleId})", state: state) is { } save)
            {
                results.Add(save);
            }
            else
                state.Rejected.Add($"Guardar 3DS {hit.TitleId}");
        }
        return results;
    }

    /// <summary>Reads a candidate's bytes and reports it only if the engine can parse them.</summary>
    private DetectedSave? TryDetect(AndroidUri treeUri, ChildDocument child, EmulatorKind kind,
        string gameLabel, ScanState state)
    {
        try
        {
            var documentUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, child.DocId);
            if (documentUri is null)
            {
                state.Trace("No se pudo construir el URI del documento REJECT");
                return null;
            }
            state.Trace($"DocumentUri={documentUri}");

            // A file already parsed at this modification time never gets re-read: rescans
            // are instant. The cache belongs to one install (ScanCache), so each fresh APK
            // re-reads every file exactly once and detection improvements (new romhack labels,
            // say) reach saves whose timestamps have not changed since the previous install.
            var cacheKey = documentUri + "#" + kind;
            var modifiedTicks = child.LastModified?.UtcTicks ?? 0;
            // A backup or a sync tool's old version is still a save the player may want: it
            // is found like the others and only starts off the shelf, in Hidden saves.
            var isCopy = SaveNoise.IsCopyPath(PathBelowRoot(state.RootDocId, child.DocId),
                kind == EmulatorKind.DraStic ? "backup" : null);
            if (isCopy) state.Trace("COPIAR (copia de seguridad o carpeta oculta): comienza en partidas ocultas");
            if (ScanCache.TryGet(cacheKey, modifiedTicks, out var cached))
            {
                state.Trace(cached is null ? "Rechazo en CACHED (sin cambios desde la última vez que no se pudo analizar)" : $"EN CACHÉ {cached.GameLabel}");
                return cached is null ? null : cached with { IsCopy = isCopy };
            }

            using var stream = Platform.AppContext.ContentResolver?.OpenInputStream(documentUri);
            if (stream is null)
            {
                state.Trace("RECHAZAR ContentResolver.OpenInputStream devolvió nulo");
                return null;
            }
            // Saves are small; a matching extension on a ROM/archive must not stall the scan.
            const long maxSaveBytes = 32 * 1024 * 1024;
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
            {
                buffer.Write(chunk, 0, read);
                if (buffer.Length > maxSaveBytes)
                {
                    state.Trace($"RECHAZAR más de {maxSaveBytes} bytes");
                    return null;
                }
            }
            if (buffer.Length == 0)
            {
                state.Trace("RECHAZAR archivo de cero bytes");
                return null;
            }

            var bytes = buffer.ToArray();
            var headerLength = Math.Min(16, bytes.Length);
            var bdspSize = bytes.Length is 956456 or 973856 or 978316 or 979108;
            state.Trace($"Longitud de BYTES={bytes.Length} encabezado16={Convert.ToHexString(bytes.AsSpan(0, headerLength))} tamaño de Bdsp conocido={bdspSize}");

            // Describe consumes a copy: the engine decrypts Switch saves in place during parsing.
            var description = engine.TryDescribe(bytes, child.Name);
            if (description is null)
            {
                state.Trace($"ANALIZADOR RECHAZADO: {engine.DescribeRejection(bytes) ?? "ISaveEngine.TryDescribe returned null"}");
                // Remembering a rejection keeps big RetroArch folders fast. A 3DS or Switch save
                // is one known file per game: always re-read it, so a read that caught the
                // emulator mid-write does not hide the game until the file changes again.
                if (!EmulatorSaveHeuristics.RequiresExtraCare(kind))
                    ScanCache.Store(cacheKey, modifiedTicks, null);
                return null;
            }
            state.Trace($"ANALIZADOR ACEPTADO juego={description.GameName} generación={description.Generation} entrenador={description.TrainerName} tiempo de juego={description.PlayTime}");

            // The label comes from the bytes alone; the save/ROM name is only a Rename prefill.
            var romName = EmulatorSaveHeuristics.FindSiblingRom(child.Name, state.Siblings);
            var guess = SaveIdentityRules.Guess(description.GameName, description.Generation, child.Name, romName, gameLabel);
            state.Trace($"IDENTITY label={guess.Label} family={guess.Family} format={guess.Format} language={description.Language ?? "-"} rom={romName ?? "-"}");
            var detected = new DetectedSave(
                documentUri.ToString()!,
                child.Name,
                guess.Label,
                kind,
                EmulatorSaveHeuristics.RequiresExtraCare(kind),
                child.LastModified,
                description.Generation,
                description.TrainerName,
                description.PlayTime,
                guess,
                romName,
                kind == EmulatorKind.PeanutsNative ? PeanutsSaveLayout.ShortFolder(EmulatorSaveHeuristics.FolderHint(child.DocId)) : EmulatorSaveHeuristics.FolderHint(child.DocId),
                Language: description.Language,
                IsCopy: isCopy,
                TrainerId: description.TrainerId,
                Dex: description.Dex,
                Lead: description.Lead);
            ScanCache.Store(cacheKey, modifiedTicks, detected);
            return detected;
        }
        catch (Exception error)
        {
            state.Trace($"EXCEPCIÓN DEL CANDIDATO {error}");
            return null; // unreadable candidates are simply not saves
        }
    }

    /// <summary>The part of a document id below the linked folder ("mGBA/Emerald.srm").</summary>
    private static string PathBelowRoot(string rootDocId, string docId)
    {
        if (rootDocId.Length > 0 && docId.StartsWith(rootDocId, StringComparison.Ordinal))
            return docId[rootDocId.Length..].TrimStart('/');
        var volume = docId.IndexOf(':');
        return volume >= 0 ? docId[(volume + 1)..] : docId;
    }

    private sealed record ChildDocument(string DocId, string Name, bool IsDirectory, DateTimeOffset? LastModified);

    /// <summary>Android's last package update time: zero-once per install, stable after.</summary>
    private static long _installEpoch = -1;

    internal static long InstallEpoch
    {
        get
        {
            if (_installEpoch >= 0) return _installEpoch;
            try
            {
                var context = Platform.AppContext;
                _installEpoch = context.PackageManager!.GetPackageInfo(context.PackageName!, 0)?.LastUpdateTime ?? 0;
            }
            catch
            {
                _installEpoch = 0; // unbustable cache is still better than a crashing scan
            }
            return _installEpoch;
        }
    }

    /// <summary>Reads the parse cache ahead, off the UI thread: the first folder scanned doesn't wait for it.</summary>
    internal static void WarmCache() => _ = Task.Run(ScanCache.Warm);

    /// <summary>
    /// Persistent parse cache keyed by document URI and kind, valid while the file keeps its
    /// last-modified time. A null entry records "this file is not a save" so rescans skip
    /// reading it entirely. It has a file of its own and holds one install's entries only.
    /// </summary>
    internal static class ScanCache
    {
        // Detection support can expand between releases: a cache of another version or of
        // another install is dropped, so a newly supported save is always retried once.
        // 9: its own file (8 and before were in the preferences, keyed with the install).
        // 10: each save keeps its party's lead, for the save choosers.
        private const int Version = 10;
        private const int MaxEntries = 512;
        private static string FilePath => Path.Combine(FileSystem.AppDataDirectory, "scan-cache.json");
        private static Dictionary<string, CacheEntry>? _entries;
        // Every entry this run looked up or stored: a full cache drops the others first.
        private static readonly HashSet<string> Used = new(StringComparer.Ordinal);
        private static readonly Lock Gate = new();
        private static bool _dirty;

        internal sealed record CacheEntry(long ModifiedTicks, DetectedSave? Save);

        internal sealed record CacheFile(int Version, long Install, Dictionary<string, CacheEntry> Entries);

        public static void Warm()
        {
            lock (Gate) Load();
        }

        public static bool TryGet(string documentId, long modifiedTicks, out DetectedSave? save)
        {
            lock (Gate)
            {
                Load();
                if (_entries!.TryGetValue(documentId, out var entry) && entry.ModifiedTicks == modifiedTicks && modifiedTicks != 0)
                {
                    Used.Add(documentId);
                    save = entry.Save;
                    return true;
                }
            }
            save = null;
            return false;
        }

        public static void Store(string documentId, long modifiedTicks, DetectedSave? save)
        {
            if (modifiedTicks == 0) return; // no timestamp, no safe caching
            lock (Gate)
            {
                Load();
                _entries![documentId] = new CacheEntry(modifiedTicks, save);
                Used.Add(documentId);
                // Files gone or renamed go first: once the cache is full, the first key can be the
                // entry just stored, whose save would then be read at every launch.
                if (_entries.Count > MaxEntries)
                    foreach (var stale in _entries.Keys.Where(key => !Used.Contains(key)).Take(_entries.Count - MaxEntries).ToList())
                        _entries.Remove(stale);
                _dirty = true;
            }
        }

        public static void Flush()
        {
            lock (Gate)
            {
                if (!_dirty || _entries is null) return;
                try
                {
                    var temporary = FilePath + ".tmp";
                    File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(new CacheFile(Version, InstallEpoch, _entries), ScanCacheJsonContext.Default.CacheFile));
                    File.Move(temporary, FilePath, overwrite: true);
                    _dirty = false;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    // Kept dirty: the next scan writes it again.
                }
            }
        }

        private static void Load()
        {
            if (_entries is not null) return;
            _entries = [];
            try
            {
                if (File.Exists(FilePath)
                    && JsonSerializer.Deserialize(File.ReadAllBytes(FilePath), ScanCacheJsonContext.Default.CacheFile) is { } file
                    && file.Version == Version && file.Install == InstallEpoch)
                    _entries = file.Entries;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                // Unreadable: every file is read again, and the next flush replaces it.
            }
            ForgetPreferenceCaches();
        }

        /// <summary>The caches kept in the preferences up to version 8, never removed when the next
        /// one came: Android read them all at every launch and rewrote them with every setting.</summary>
        private static void ForgetPreferenceCaches()
        {
            for (var version = 1; version <= 8; version++)
                if (Preferences.Default.ContainsKey($"scan_cache_v{version}"))
                    Preferences.Default.Remove($"scan_cache_v{version}");
        }
    }

    private void FindFilesRecursive(AndroidUri treeUri, string parentDocId, int maxDepth,
        CancellationToken cancellationToken, Action<ChildDocument> onFile, ScanState state,
        bool diagnostic = false)
    {
        if (maxDepth <= 0)
        {
            if (diagnostic) state.Trace($"LÍMITE DE PROFUNDIDAD alcanzado en {parentDocId}");
            return;
        }
        var children = ListChildren(treeUri, parentDocId);
        var siblings = children.Where(x => !x.IsDirectory).Select(x => x.Name).ToArray();
        if (diagnostic) state.Trace($"WALK profundidadRemaining={maxDepth} padre={parentDocId} niños={children.Count}");
        foreach (var child in children)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (child.IsDirectory)
            {
                if (diagnostic) state.Trace($"Nombre DIR={child.Name} docId={child.DocId}");
                if (IsPruned(parentDocId, child.Name, state.Kind))
                {
                    if (diagnostic) state.Trace($"Directorio podado {child.Name}");
                    continue;
                }
                FindFilesRecursive(treeUri, child.DocId, maxDepth - 1, cancellationToken, onFile, state, diagnostic);
            }
            else
            {
                state.Siblings = siblings;
                onFile(child);
            }
        }
    }

    private static string? NavigatePath(AndroidUri treeUri, string fromDocId, string[] segments, Action<string>? trace = null)
    {
        var current = fromDocId;
        foreach (var segment in segments)
        {
            var children = ListChildren(treeUri, current);
            trace?.Invoke($"En {current}: {children.Count} niños [{string.Join(", ", children.Select(x => x.IsDirectory ? x.Name + "/" : x.Name))}]");
            var next = children.FirstOrDefault(x => x.IsDirectory && x.Name == segment);
            if (next is null)
            {
                trace?.Invoke($"Falta el segmento de directorio '{segment}'");
                return null;
            }
            trace?.Invoke($"Coincidencia '{segment}' -> {next.DocId}");
            current = next.DocId;
        }
        return current;
    }

    private static List<ChildDocument> ListChildren(AndroidUri treeUri, string parentDocId)
    {
        var results = new List<ChildDocument>();
        var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, parentDocId);
        if (childrenUri is null) return results;

        string[] projection =
        [
            DocumentsContract.Document.ColumnDocumentId,
            DocumentsContract.Document.ColumnDisplayName,
            DocumentsContract.Document.ColumnMimeType,
            DocumentsContract.Document.ColumnLastModified,
        ];
        var cursor = Platform.AppContext.ContentResolver?.Query(childrenUri, projection, null, null, null);
        if (cursor is null) return results;
        try
        {
            while (cursor.MoveToNext())
            {
                var docId = cursor.GetString(0);
                var name = cursor.GetString(1);
                if (docId is null || name is null) continue;
                var isDirectory = cursor.GetString(2) == DocumentsContract.Document.MimeTypeDir;
                var modifiedMs = cursor.GetLong(3);
                results.Add(new ChildDocument(docId, name, isDirectory,
                    modifiedMs > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(modifiedMs) : null));
            }
        }
        finally
        {
            ContentCursors.Release(cursor);
        }
        return results;
    }
}

[JsonSerializable(typeof(AndroidEmulatorScanner.ScanCache.CacheFile))]
internal partial class ScanCacheJsonContext : JsonSerializerContext;
