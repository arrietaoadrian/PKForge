namespace PKForge.Domain;

/// <summary>What a group of plan steps does, in the order the review lists them.</summary>
public enum LivingDexGroupKind
{
    /// <summary>Pokémon moving into the destination as they are.</summary>
    Move,
    /// <summary>Spare trade-evolution Pokémon evolving on the way in.</summary>
    Evolve,
    /// <summary>Bank entries moving into their dex-ordered slot.</summary>
    Sort,
    /// <summary>Steps that cannot run (no room, or the dry run refused them): they stay put.</summary>
    CannotMove,
    /// <summary>Nobody owns one: the player has to catch it.</summary>
    Catch,
}

/// <summary>How many Pokémon one save (or the Bank) gives to a group.</summary>
public sealed record LivingDexSourceShare(string Id, string Label, int Count);

/// <summary>One group of the review, with its plain-language sentence.</summary>
/// <param name="Title">The sentence the review shows ("Move 96 Pokémon from 4 games").</param>
/// <param name="Detail">One line under it: who gives what, or what happens.</param>
/// <param name="From">Sources giving to this group, most first.</param>
public sealed record LivingDexGroup(
    LivingDexGroupKind Kind,
    string Title,
    string Detail,
    IReadOnlyList<LivingDexStep> Steps,
    IReadOnlyList<LivingDexSourceShare> From);

/// <summary>A plain-language caveat on one step: a short row label and the full sentence.</summary>
public sealed record LivingDexCaveat(string Short, string Long, bool Serious);

/// <summary>
/// Turns a <see cref="LivingDexPlan"/> into the sentences the Autopilot's review shows.
/// Pure and deterministic, so every wording the player reads is testable.
/// </summary>
public static class LivingDexPlanSummary
{
    public static string Count(int count, string one, string many) => $"{count} {(count == 1 ? one : many)}";

    /// <summary>"the Bank" for the Bank, else the cartridge name.</summary>
    public static string Place(string id, string label) => id == LivingDexPlanner.BankId ? "the Bank" : label;

    /// <summary>The review's groups; <paramref name="failed"/> marks steps the dry run refused.</summary>
    public static IReadOnlyList<LivingDexGroup> Group(LivingDexPlan plan, Func<LivingDexStep, bool>? failed = null)
    {
        bool Stuck(LivingDexStep s) => s.Kind != LivingDexStepKind.Guide && (s.Blocked is not null || failed?.Invoke(s) == true);
        var labels = plan.Sources.ToDictionary(s => s.Id, s => s.Label, StringComparer.Ordinal);
        string LabelOf(string? id) => id is null ? "?" : labels.GetValueOrDefault(id) ?? id;

        IReadOnlyList<LivingDexSourceShare> Shares(IEnumerable<LivingDexStep> steps) => [.. steps
            .Where(s => s.SourceId is not null)
            .GroupBy(s => s.SourceId!, StringComparer.Ordinal)
            .Select(g => new LivingDexSourceShare(g.Key, LabelOf(g.Key), g.Count()))
            .OrderByDescending(s => s.Count).ThenBy(s => s.Label, StringComparer.Ordinal)];

        static string Breakdown(IReadOnlyList<LivingDexSourceShare> from) =>
            string.Join(" · ", from.Take(4).Select(s => $"{(s.Id == LivingDexPlanner.BankId ? "Banco" : s.Label)} {s.Count}"))
            + (from.Count > 4 ? $" · +{from.Count - 4} más" : "");

        var groups = new List<LivingDexGroup>();

        var moves = plan.Steps.Where(s => s.Kind == LivingDexStepKind.Move && !Stuck(s)).ToList();
        if (moves.Count > 0)
        {
            var from = Shares(moves);
            groups.Add(new(LivingDexGroupKind.Move, $"Mover {Count(moves.Count, "Pokémon", "Pokémon")}{FromWhere(from)}",
                from.Count > 1 ? Breakdown(from) : "Spare ones only.", moves, from));
        }

        var evolves = plan.Steps.Where(s => s.Kind == LivingDexStepKind.EvolveAndMove && !Stuck(s)).ToList();
        if (evolves.Count > 0)
            groups.Add(new(LivingDexGroupKind.Evolve, $"Evolucionar {evolves.Count} mediante el comercio en camino",
                "", evolves, Shares(evolves)));

        var sorts = plan.Steps.Where(s => s.Kind == LivingDexStepKind.Arrange && !Stuck(s)).ToList();
        if (sorts.Count > 0)
            groups.Add(new(LivingDexGroupKind.Sort, $"Ordenar {Count(sorts.Count, "Pokémon", "Pokémon")} que ya está en el banco",
                "", sorts, []));

        var stuck = plan.Steps.Where(Stuck).ToList();
        if (stuck.Count > 0)
            groups.Add(new(LivingDexGroupKind.CannotMove, $"{Count(stuck.Count, "Pokémon", "Pokémon")} no puede moverse",
                "Pick one to see why.", stuck, Shares(stuck)));

        var catches = plan.Steps.Where(s => s.Kind == LivingDexStepKind.Guide).ToList();
        if (catches.Count > 0)
            groups.Add(new(LivingDexGroupKind.Catch, $"Aún por capturar: {catches.Count}",
                "Pick one to see where.", catches, []));

        return groups;
    }

    private static string FromWhere(IReadOnlyList<LivingDexSourceShare> from) => from switch
    {
        [] => "",
        [var one] => $" de {Place(one.Id, one.Label)}",
        _ when from.All(s => s.Id != LivingDexPlanner.BankId) => $" de {from.Count} juegos",
        _ => $" de {Count(from.Count(s => s.Id != LivingDexPlanner.BankId), "juego", "juegos")} y el banco",
    };

    /// <summary>A group's name on its plate, which shows the count apart ("Move from the Bank").</summary>
    public static string PlateTitle(LivingDexGroup group) => group.Kind switch
    {
        LivingDexGroupKind.Move => $"Move{FromWhere(group.From)}",
        LivingDexGroupKind.Evolve => "Evolve by trade on the way",
        LivingDexGroupKind.Sort => "Sort what's in the Bank",
        LivingDexGroupKind.CannotMove => "Can't move",
        _ => "Still to catch",
    };

    /// <summary>The review's first sentence: what the destination becomes.</summary>
    public static string Headline(LivingDexPlan plan)
    {
        var where = plan.DestinationKind == LivingDexSourceKind.Bank ? "Your Bank living dex" : $"La destreza viviente de {plan.DestinationLabel}";
        var gain = plan.CoveredAfter - plan.CoveredBefore;
        if (plan.CoveredBefore >= plan.TargetCount) return $"{where} está completo: {plan.TargetCount} de {plan.TargetCount}.";
        return gain > 0
            ? $"{where} pasa de {plan.CoveredBefore} a {plan.CoveredAfter} de {plan.TargetCount} (+{gain})."
            : $"{where} tiene {plan.CoveredBefore} de {plan.TargetCount}. Nada de lo que posees puede llenar el resto todavía.";
    }

    /// <summary>A step's caveats in plain words, most serious first.</summary>
    public static IReadOnlyList<LivingDexCaveat> Caveats(LivingDexWarnings warnings, bool? landsLegal = null)
    {
        var list = new List<LivingDexCaveat>();
        if (landsLegal == false)
            list.Add(new("may be flagged", "Allí se consideraría ilegal. El juego aún lo cargará.", true));
        if (warnings.HasFlag(LivingDexWarnings.IllegalSource))
            list.Add(new("already flagged", "It's already flagged as illegal where it is now.", true));
        if (warnings.HasFlag(LivingDexWarnings.LastCopy))
            list.Add(new("only copy", "Its game won't have another one. You allowed this.", true));
        if (warnings.HasFlag(LivingDexWarnings.Downgrade))
            list.Add(new("older game", "Pasa a un juego más antiguo: sus movimientos, habilidad o pelota pueden cambiar para adaptarse.", false));
        if (warnings.HasFlag(LivingDexWarnings.FromParty))
            list.Add(new("from party", "It leaves your party. You allowed this.", false));
        return list;
    }
}
