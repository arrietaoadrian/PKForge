using PKForge.Domain;

namespace PKForge.App.Views;

public sealed partial class BoxBrowserPage
{
    /// <summary>The random team by touch: everything it is drawn from, and who came out, on one page.</summary>
    private async Task ShowRandomTeamPageAsync()
    {
        var services = IPlatformApplication.Current?.Services;
        if (Denied(SaveAction.CreateMon) || _sessionsFor() is not { } session || services?.GetService<IGameDataService>() is not { } data || services.GetService<ILegalizerService>() is not { } legalizer) return;
        // Only species this game holds: one it lacks could never be made.
        var pool = Enumerable.Range(1, session.MaxSpeciesId).Where(s => s < data.SpeciesNames.Count && data.SpeciesNames[s].Length > 0 && Engine.SaveDataSupport.Holds(session, s)).ToList();
        if (await RandomTeamWindow.ShowAsync(_hostGrid, _sprites, session, data.SpeciesNames, pool) is { } choice)
            await PlaceRandomTeamAsync(session, data, legalizer, choice.Team, choice.Party);
    }

    /// <summary>Makes each of a team legal, then puts them in the party while it has room, or in the first empty slots of the boxes, in one write.</summary>
    private async Task PlaceRandomTeamAsync(ISaveEngineSession session, IGameDataService data, ILegalizerService legalizer, IReadOnlyList<(int Species, int Level)> team, bool party)
    {
        var overlay = LoadingOverlay.Show(_hostGrid, "Generating team…");
        try
        {
            var made = new List<(byte[] Data, string? Format)>();
            var missed = new List<string>();
            foreach (var (species, level) in team)
            {
                var mon = await Task.Run(() => legalizer.GenerateData(session, new GenerationRequest(species, level, Shiny: false, null, null, null, null)));
                if (mon is not null) made.Add((mon.Data, mon.Info.Format));
                else missed.Add(data.SpeciesNames[species]);
            }
            if (made.Count == 0) { _viewModel.Status = "PKForge couldn't make this team legal."; return; }
            // Said after the write: the player saw six and must know which ones are not there.
            var shortfall = missed.Count == 0 ? "" : $" No se pudo crear para este juego: {string.Join(", ", missed)}.";
            var empties = party ? [] : SlotPlanning.FreeSlotsFrom(_viewModel.LiveSlots, null).Take(made.Count).ToArray();
            if (!party && empties.Length < made.Count)
            {
                _viewModel.Status = $"No hay suficientes espacios para cajas vacías (se necesitan {made.Count}).";
                return;
            }
            var ok = await _viewModel.RunMutationAsync(s =>
            {
                if (party)
                {
                    // The party only takes newcomers while it has room; it never gives a member up.
                    var joined = 0;
                    while (joined < made.Count && s.ImportSlot(-1, joined, made[joined].Data, made[joined].Format)) joined++;
                    return joined == 0
                        ? new GenerationOutcome(false, "El equipo está lleno. Primero mueve un Pokémon a una caja o rueda hacia las cajas.")
                        : new GenerationOutcome(true, (joined < made.Count ? $"{joined} de {made.Count} se unió al equipo y luego se llenó." : $"Equipo aleatorio de {joined} listo en tu equipo.") + shortfall);
                }
                // Checked again on the save itself: a roll never replaces a stored Pokémon.
                if (empties.Any(room => !s.ReadEntity(room.Box, room.Slot).IsEmpty)) return new GenerationOutcome(false, "Las cajas cambiaron mientras se construía el equipo. Rueda de nuevo.");
                for (var i = 0; i < made.Count; i++) s.ImportSlot(empties[i].Box, empties[i].Slot, made[i].Data, made[i].Format);
                return new GenerationOutcome(true, $"Equipo aleatorio de {made.Count} colocado en las cajas." + shortfall);
            }, Math.Max(0, _viewModel.SelectedSlot), refreshSlot: false, action: SaveAction.CreateMon);
            if (!ok) return;
            _viewModel.RefreshAllSlots(includeEmptyPartySlots: party);
            _canvas.InvalidateSurface();
        }
        finally { overlay.Close(); }
    }
}
