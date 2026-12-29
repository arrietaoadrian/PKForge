using PKForge.App.Services;
using PKForge.App.ViewModels;
using PKForge.Domain;
using PKForge.Engine;

namespace PKForge.App.Views;

/// <summary>
/// The save's Pokédex: its regions on the disc, their species in tiles, and the one under the cursor
/// at the right. A turns a species from not seen to seen to caught; what changed is written on
/// leaving. It also shows the species no box holds, to make the ones picked.
/// </summary>
internal sealed partial class DexWindow : DialWindow
{
    private static readonly string[] FilterNames = ["All", "Seen", "Caught", "Missing"];

    private readonly BoxBrowserViewModel _viewModel;
    private readonly ISaveEngineSession _session;
    private readonly ILegalizerService _legalizer;
    private readonly IGameDataService _data;
    private readonly Dictionary<int, (bool Seen, bool Caught)> _states;
    private readonly Dictionary<int, (bool Seen, bool Caught)> _staged = [];
    private readonly List<int> _species, _missing;
    private readonly HashSet<int> _picked = [], _research;
    private readonly bool _hasResearch;
    private readonly SecondScreenState? _second;
    private readonly SecondScreenClaim? _claim;
    private List<DexRegions.Region> _regions = [];
    private List<int> _shown = [];
    private bool _gaps;
    private string _query = "", _status = "";
    private int _filter, _cried;

    public static async Task ShowAsync(Grid host, BoxBrowserViewModel viewModel, ISaveEngineSession session, ILegalizerService legalizer, IGameDataService data, ISpriteService sprites)
    {
        var loader = LoadingOverlay.Show(host, "Opening the Pokédex…");
        DexWindow window;
        try
        {
            var (states, missing, research) = await Task.Run(() =>
            {
                var read = new Dictionary<int, (bool, bool)>();
                var max = Math.Min(data.SpeciesNames.Count, session.GetDexProgress().Total + 1);
                for (var id = 1; id < max; id++)
                {
                    // A species the game has no dex cell for would take the edit and drop it on save.
                    if (data.SpeciesNames[id].Length == 0 || !session.IsDexSpecies(id)) continue;
                    var state = session.GetDexEntry(id);
                    read[id] = (state.Seen, state.Caught);
                }
                // Legends: Arceus keeps a research page per species.
                return (read, session.GetMissingSpecies(), LegendsResearchService.Supports(session) ? LegendsResearchService.GetSpecies(session).ToHashSet() : null);
            });
            window = new DexWindow(host, sprites, viewModel, session, legalizer, data, states, [.. missing], research);
        }
        catch (Exception error)
        {
            AppLog.Error("dex", "The Pokédex could not be read", error);
            viewModel.Status = $"No se pudo abrir la Pokédex. {ErrorText.Plain(error)}";
            return;
        }
        finally { loader.Close(); }
        await window.Completion;
    }

    private DexWindow(Grid host, ISpriteService sprites, BoxBrowserViewModel viewModel, ISaveEngineSession session, ILegalizerService legalizer, IGameDataService data,
        Dictionary<int, (bool Seen, bool Caught)> states, List<int> missing, HashSet<int>? research) : base(host, sprites)
    {
        (_viewModel, _session, _legalizer, _data) = (viewModel, session, legalizer, data);
        (_states, _species, _missing) = (states, [.. states.Keys.Order()], missing);
        (_research, _hasResearch) = (research ?? [], research is not null);
        // The second screen shows the Pokédex page of the species under the cursor.
        _second = IPlatformApplication.Current?.Services.GetService<SecondScreenState>();
        _claim = _second?.Routes.OpenOverlay(SecondScreenOwner.Pokedex);
        Find();
        Open();
        Aimed();
    }

    protected override void Closing()
    {
        _grid?.Free();
        _claim?.Release();
        if (_second is not null) _second.PreviewSpecies = null;
    }

    private List<int> Source => _gaps ? _missing : _species;

    protected override IReadOnlyList<(string Name, string Icon)> Pages => _regions.Count == 0 ? [("Pokédex", "art_dex")] : [.. _regions.Select(r => (r.Name, ""))];

    private (bool Seen, bool Caught) StateOf(int id) => _staged.TryGetValue(id, out var staged) ? staged : _states.GetValueOrDefault(id);

    private bool Passes(int id) => _filter switch { 1 => StateOf(id).Seen, 2 => StateOf(id).Caught, 3 => !StateOf(id).Caught, _ => true };

    /// <summary>The open region's species, or every one the search finds; the cursor goes on one of them.</summary>
    private void Find(int? on = null)
    {
        _regions = [.. DexRegions.All.Where(r => Source.Any(id => id >= r.First && id <= r.Last))];
        if (on is { } wanted && _regions.FindIndex(r => wanted >= r.First && wanted <= r.Last) is >= 0 and var page) _page = page;
        _page = Math.Clamp(_page, 0, Math.Max(0, _regions.Count - 1));
        var query = _query.Trim();
        _shown = [.. Source.Where(id => (_gaps || Passes(id)) && (query.Length > 0
            ? _data.SpeciesNames[id].Contains(query, StringComparison.CurrentCultureIgnoreCase) || id.ToString() == query.TrimStart('#', '0')
            : _regions.Count == 0 || (id >= _regions[_page].First && id <= _regions[_page].Last)))];
        var at = on is { } sought ? Math.Max(0, _shown.FindIndex(id => id >= sought)) : 0;
        (_row, _cursor, _spot) = (0, $"d{at}", $"d{at}");
    }

    private int? Chosen => At("d") is { } i && i < _shown.Count ? _shown[i] : null;

    protected override void Lay()
    {
        Many("d", _shown.Count, ByTouch ? Across : 8, 44, Foot, 44, i =>
        {
            var id = _shown[i];
            var state = StateOf(id);
            var name = _data.SpeciesNames[id];
            var cell = Cell("", EditKind.Tile) with { Look = new SpriteLook(id, 0, false), Value = $"{id:000}" };
            return _gaps
                ? (cell with { On = _picked.Contains(id) }, new Stop(() => Pick(id), name, _picked.Contains(id) ? "picked." : "not in your boxes.", Verb: _picked.Contains(id) ? "Leave it" : "Pick"))
                : (cell with { Dark = !state.Seen, On = state.Caught }, new Stop(() => Step(id), name, (state.Caught ? "caught" : state.Seen ? "seen" : "not seen") + (_staged.ContainsKey(id) ? ", not saved yet." : "."), Verb: state.Caught ? "Not seen" : state.Seen ? "Caught" : "Seen"));
        });
        if (_shown.Count == 0) _empty = _query.Length > 0 ? $"Ninguna especie coincide con \"{_query}\"." : _gaps ? "Every species is in your boxes." : "No species here.";
        if (_gaps)
        {
            Do($"Haz {_picked.Count} de ellos", "px_create", MakeAsync, "+", "Make", off: _picked.Count == 0);
            var all = _picked.Count == _missing.Count;
            Do(all ? "Pick none" : "Pick them all", "px_selectall", () => { if (all) _picked.Clear(); else _picked.UnionWith(_missing); }, "Y", all ? "None" : "All");
            Do("Go to a number", "px_code", GoToAsync);
            Do("Back to the Pokédex", "art_dex", () => { _gaps = false; Find(Chosen); }, "X", "Pokédex");
            return;
        }
        if (_staged.Count > 0) Do($"Guardar {_staged.Count} {(_staged.Count == 1 ? "cambio" : "cambios")}", "art_legal", SaveAsync, "+", "Save", off: false);
        if (Chosen is { } on)
        {
            if (_session is SaveEngineSession) Do("How to get it", "art_howtoget", () => EncounterGallery.ShowForSpeciesAsync(_host, _viewModel, _session, on, 0, () => { }), "X", "How to get it");
            if (_research.Contains(on)) Do("Research tasks", "art_records", async () =>
            {
                // Written at once, not kept for later.
                if (await ResearchTasksEditor.ShowAsync(_host, _viewModel, _session, on, _data.SpeciesNames[on])) Reread([on]);
            });
        }
        Do($"Mostrar: {FilterNames[_filter]}", "px_filter", FindAsync, "-", "Find");
        Do("More", "art_settings", MoreAsync, _staged.Count > 0 ? null : "+");
    }

    private Task Pick(int id)
    {
        if (!_picked.Remove(id)) _picked.Add(id);
        return Task.CompletedTask;
    }

    /// <summary>Not seen, seen, caught, from what it is now. Back to what the save holds is no change.</summary>
    private Task Step(int id)
    {
        var next = StateOf(id) switch { { Seen: false } => (true, false), { Caught: false } => (true, true), _ => (false, false) };
        Stage(id, next);
        return Task.CompletedTask;
    }

    private void Stage(int id, (bool, bool) state)
    {
        _stamp++;
        if (_states.TryGetValue(id, out var saved) && saved == state) _staged.Remove(id);
        else _staged[id] = state;
    }

    private void Reread(IEnumerable<int> species)
    {
        _stamp++;
        foreach (var id in species.ToList())
        {
            var state = _session.GetDexEntry(id);
            _states[id] = (state.Seen, state.Caught);
        }
    }

    protected override EditScene Dress(EditScene scene)
    {
        var region = _regions.Count == 0 ? null : _regions[_page];
        var here = region is null ? Source : [.. Source.Where(id => id >= region.First && id <= region.Last)];
        var facts = new List<(string, string)>();
        if (!_gaps)
        {
            facts.Add(("Seen", $"{_species.Count(id => StateOf(id).Seen)} de {_species.Count}"));
            facts.Add(("Caught", $"{_species.Count(id => StateOf(id).Caught)} de {_species.Count}"));
        }
        else facts.Add(("Picked", $"{_picked.Count} de {_missing.Count}"));
        return scene with
        {
            Title = _query.Length > 0 ? "Search" : _gaps ? $"{region?.Name}, falta" : region?.Name ?? "Pokédex",
            Aside = _query.Length > 0 ? $"\"{_query}\", {_shown.Count} encontrado" : _gaps ? $"{here.Count} sin casilla" : $"{here.Count(id => StateOf(id).Caught)} de {here.Count} capturados",
            Look = Chosen is { } id0 ? new SpriteLook(id0, 0, false) : null, Emblem = "art_dex",
            Types = ByTouch && Chosen is { } typed ? _session.GetSpeciesTypes(typed) : [], Name = Chosen is { } on ? _data.SpeciesNames[on] : "Pokédex", Facts = facts,
            Told = _status.Length > 0 ? _status : scene.Told, More = _status.Length > 0 ? "" : scene.More,
        };
    }

    protected override IEnumerable<(string, string)> LastKeys => [("LR", "Region"), ("B", _query.Length > 0 ? "All of them" : "Close")];

    protected override void Aimed()
    {
        _status = "";
        if (ActOf(_cursor) is null) Build();
        if (Chosen is not { } id) return;
        if (_second is not null) _second.PreviewSpecies = id;
        // It cries once the cursor rests on it, as HOME's Pokédex does.
        if (id == _cried) return;
        _cried = id;
        IPlatformApplication.Current?.Services.GetService<CryService>()?.PlaySettled(id, 0, _session.Generation);
    }

    protected override void TurnPage(int page)
    {
        _query = "";
        _page = (page + Pages.Count) % Pages.Count;
        Find();
        Build();
        Aimed();
    }

    // ── What can be done ───────────────────────────────────────────────────

    private async Task MoreAsync()
    {
        const string Gaps = "Fill the gaps", Seen = "See them all", Complete = "Complete it", Perfect = "Perfect all research", Undo = "Undo changes", Number = "Go to a number";
        var options = new List<PadOption>
        {
            new(Gaps, IconPath: "create", Detail: $"{_missing.Count} especies no están en ningún cuadro."),
            new(Seen, IconPath: "show", Detail: $"{_species.Count(id => !StateOf(id).Seen)} queda."),
            new(Complete, IconPath: "pokedex", Detail: $"Todos los {_species.Count} capturados."),
        };
        if (_hasResearch) options.Add(new(Perfect, IconPath: "selectall", Detail: "Saved right away."));
        // For the fingers, Undo stands on the page, and the list has no other way to a number.
        if (ByTouch) options.Add(new(Number, IconPath: "code"));
        else if (_staged.Count > 0) options.Add(new(Undo, IconPath: "undo", Detail: $"{_staged.Count} no guardado."));
        switch (await PadMenu.ShowAsync(_host, "Pokédex", null, [.. options]))
        {
            case Gaps: (_gaps, _query, _filter) = (true, "", 0); Find(Chosen); break;
            case Seen: foreach (var id in _species) Stage(id, (true, StateOf(id).Caught)); break; // the caught stay caught
            case Complete: foreach (var id in _species) Stage(id, (true, true)); break;
            case Perfect: if (await ResearchTasksEditor.PerfectAllAsync(_host, _viewModel)) Reread(_species); break;
            case Undo: _staged.Clear(); break;
            case Number: await GoToAsync(); break;
        }
    }

    /// <summary>−: a name, a number, or only the ones in one state.</summary>
    private async Task FindAsync()
    {
        const string Name = "Search a name", Number = "Go to a number";
        var choice = await PadMenu.ShowAsync(_host, "Find", null, [new(Name, IconPath: "search"), new(Number, IconPath: "code"),
            .. FilterNames.Select((name, i) => new PadOption(name, IconPath: "filter", Detail: i == _filter ? "Shown now." : null))]);
        if (choice == Name) await SearchAsync();
        else if (choice == Number) await GoToAsync();
        else if (Array.IndexOf(FilterNames, choice) is >= 0 and var picked) { _filter = picked; Find(Chosen); }
    }

    private async Task SearchAsync()
    {
        if (await TextPopup.ShowLineAsync(_host, "Search", "Part of the name, or a number", _query, confirm: "Search") is not { } typed) return;
        (_query, _filter) = (typed.Trim(), 0);
        Find();
    }

    private async Task GoToAsync()
    {
        if (Source.Count == 0 || await StatsPopup.ShowSingleAsync(_host, "Go to No.", Chosen ?? Source[0], Source.Max(), min: 1) is not { } number) return;
        (_query, _filter) = ("", 0);
        Find(Source.Where(id => id >= number).DefaultIfEmpty(Source.Max()).Min());
    }

    private async Task MakeAsync()
    {
        if (_picked.Count == 0) return;
        List<int> species = [.. _picked.Order()];
        var overlay = LoadingOverlay.Show(_host, "Making them…");
        try
        {
            var made = await _viewModel.RunMutationAsync(s => _legalizer.FillSpecies(s, species, (done, total) => overlay.Report(done, total)),
                Math.Max(0, _viewModel.SelectedSlot), refreshSlot: false, action: SaveAction.CreateMon);
            _status = _viewModel.Status;
            _viewModel.RefreshAllSlots();
            if (!made) return;
            Changed = true;
            _missing.RemoveAll(_picked.Contains);
            _picked.Clear();
            Find();
        }
        finally { overlay.Close(); }
    }

    private async Task SaveAsync() => await WriteAsync();

    private async Task<bool> WriteAsync()
    {
        var staged = _staged.ToDictionary(x => x.Key, x => x.Value);
        if (staged.Count == 0) return true;
        var saved = await _viewModel.RunMutationAsync(s =>
        {
            foreach (var (species, state) in staged) s.SetDexEntry(species, state.Seen, state.Caught);
            return new GenerationOutcome(true, $"Dex actualizado para {staged.Count} especies.");
        }, Math.Max(0, _viewModel.SelectedSlot), refreshSlot: false, action: SaveAction.EditDex);
        // Not written: the page stays open with the changes, instead of closing as if it had worked.
        _status = saved ? $"Guardadas, {staged.Count} especies." : "Not saved. Your changes are still here.";
        if (!saved) return false;
        foreach (var (species, state) in staged) _states[species] = state;
        _staged.Clear();
        _stamp++;
        return Changed = true;
    }

    public override async Task<bool> LeaveAsync()
    {
        if (_busy || _closed) return false;
        if (_query.Length > 0)
        {
            var on = Chosen;
            _query = "";
            Find(on);
            Build();
            return false;
        }
        if (_staged.Count > 0)
        {
            // One close at a time: B again while the question or the write is up starts nothing.
            _busy = true;
            try
            {
                const string Save = "Save", Drop = "Don't save";
                var answer = await PadMenu.ShowAsync(_host, "Save the Pokédex?", $"{_staged.Count} especies cambiaron.",
                    new PadOption(Save, IconPath: "confirm"), new PadOption(Drop, IconPath: "undo"), new PadOption("Keep editing", IconPath: "back"));
                if (answer != Drop && (answer != Save || !await WriteAsync())) return false;
            }
            finally { _busy = false; if (!_closed) Build(); }
        }
        Close(Changed);
        return true;
    }
}
