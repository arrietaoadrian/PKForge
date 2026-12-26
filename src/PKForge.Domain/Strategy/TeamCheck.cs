namespace PKForge.Domain.Strategy;

/// <summary>One Pokémon of the team being checked, as its game stores it.</summary>
public sealed record TeamMember(
    string Name,
    SpeciesForm Mon,
    SpriteLook Look,
    IReadOnlyList<int> Types,
    int? Ability,
    string? AbilityName,
    string? Item,
    IReadOnlyList<AttackMove> Moves,
    int Speed,
    int Level);

/// <summary>One attacking type against the whole team: each member's factor, and the counts.</summary>
public sealed record TeamTypeRow(int Type, IReadOnlyList<double> Factors)
{
    public int Weak => Factors.Count(f => f > 1);
    public int Resist => Factors.Count(f => f is > 0 and < 1);
    public int Immune => Factors.Count(f => f == 0);

    /// <summary>A hole: half the team or more is weak, and nothing resists or ignores it.</summary>
    public bool IsHole => Factors.Count > 0 && Weak * 2 >= Factors.Count && Weak >= 2 && Resist + Immune == 0;
}

/// <summary>A common Pokémon of the format that this team handles badly.</summary>
/// <param name="HitsSuperEffective">Members its common moves hit super-effectively.</param>
/// <param name="Faster">Members slower than its common speed (at the format's level).</param>
public sealed record TeamThreat(SpeciesForm Mon, double Usage, IReadOnlyList<int> MoveTypes, IReadOnlyList<string> HitsSuperEffective,
    int Speed, IReadOnlyList<string> Faster);

/// <summary>A tip generated from the team's own data: the line and why it was said.</summary>
public sealed record TeamTip(string Text, string Why);

/// <summary>Everything Team check shows.</summary>
public sealed record TeamReport(
    TypeEra Era,
    IReadOnlyList<TeamMember> Members,
    IReadOnlyList<TeamTypeRow> Rows,
    CoverageReport Coverage,
    IReadOnlyList<TeamMember> SpeedOrder,
    IReadOnlyList<TeamThreat> Threats,
    IReadOnlyList<TeamTip> Tips,
    string? FormatLabel)
{
    public IEnumerable<TeamTypeRow> Holes => Rows.Where(r => r.IsHole);
}

/// <summary>
/// Team check: how a party or a box stands against each attacking type, what its moves reach,
/// who moves first, which common Pokémon of the format it fears, and tips written by rules over
/// those numbers (never prose from elsewhere). Pure: everything game-specific arrives as data.
/// </summary>
public static class TeamCheck
{
    /// <param name="usage">The format's usage (most used first), or empty for no threats.</param>
    /// <param name="speciesTypes">Types of a species in this game (for threats).</param>
    /// <param name="baseStats">Base stats of a species in this game (for threats' speeds).</param>
    /// <param name="move">A move's type and category in this game; null for unknown ids.</param>
    public static TeamReport Analyze(int generation, IReadOnlyList<TeamMember> team, StrategyFormat? format,
        IReadOnlyList<UsageEntry> usage, Func<SpeciesForm, IReadOnlyList<int>?> speciesTypes,
        Func<SpeciesForm, BaseStats?> baseStats, Func<int, AttackMove?> move, Func<SpeciesForm, string>? speciesName = null, int threatPool = 40, int threatCount = 5)
    {
        ArgumentNullException.ThrowIfNull(team);
        ArgumentNullException.ThrowIfNull(usage);
        ArgumentNullException.ThrowIfNull(speciesTypes);
        ArgumentNullException.ThrowIfNull(baseStats);
        ArgumentNullException.ThrowIfNull(move);
        var era = TypeChart.EraOf(generation);
        var rows = TypeChart.Types(era)
            .Select(type => new TeamTypeRow(type, [.. team.Select(m => Matchup.Against(generation, type, m.Types, m.Ability))]))
            .ToList();
        var coverage = Matchup.Coverage(generation, team.SelectMany(m => m.Moves));
        var speedOrder = team.OrderByDescending(m => m.Speed).ThenBy(m => m.Name, StringComparer.Ordinal).ToList();
        var threats = format is null ? [] : Threats(generation, team, format, usage, speciesTypes, baseStats, move, threatPool, threatCount);
        var tips = Tips(generation, team, rows, coverage, threats, format, usage, speciesName);
        return new TeamReport(era, team, rows, coverage, speedOrder, threats, tips, format?.Label);
    }

    private static List<TeamThreat> Threats(int generation, IReadOnlyList<TeamMember> team, StrategyFormat format,
        IReadOnlyList<UsageEntry> usage, Func<SpeciesForm, IReadOnlyList<int>?> speciesTypes,
        Func<SpeciesForm, BaseStats?> baseStats, Func<int, AttackMove?> move, int pool, int count)
    {
        var mine = team.Select(m => m.Mon).ToHashSet();
        var found = new List<(TeamThreat Threat, int Score)>();
        foreach (var entry in usage.Take(pool))
        {
            if (mine.Contains(entry.Mon) || speciesTypes(entry.Mon) is null) continue;
            // Its common attacks: the moves at least a fifth of its sets carry.
            var attacks = entry.Moves.Where(m => m.Part >= 0.2)
                .Select(m => move(m.Value.Move) is { } fact ? fact with { Type = m.Value.Type ?? fact.Type } : (AttackMove?)null)
                .OfType<AttackMove>().Where(a => a.Damaging).ToList();
            if (attacks.Count == 0) continue;
            var hit = team.Where(member => attacks.Any(a => Matchup.MoveAgainst(generation, a, member.Types, member.Ability) > 1))
                .Select(member => member.Name).ToList();
            var speed = 0;
            var faster = new List<string>();
            if (baseStats(entry.Mon) is { } stats)
            {
                var spread = entry.Spreads.Count > 0 ? entry.Spreads[0].Value : null;
                speed = SpeedTiers.Stat(generation, stats.Spe, 31, spread?.EVs[5] ?? (generation <= 2 ? 252 : 0), format.Level,
                    generation <= 2 || spread is null ? 10 : SpeedTiers.NatureTenths(spread.Nature));
                faster = [.. team.Where(m => m.Speed < speed).Select(m => m.Name)];
            }
            if (hit.Count * 2 < Math.Max(2, team.Count)) continue;
            found.Add((new TeamThreat(entry.Mon, entry.Usage, [.. attacks.Select(a => a.Type).Distinct()], hit, speed, faster),
                hit.Count * 2 + (faster.Count * 2 >= team.Count ? 1 : 0)));
        }
        return [.. found.OrderByDescending(f => f.Score).ThenByDescending(f => f.Threat.Usage).Take(count).Select(f => f.Threat)];
    }

    private static List<TeamTip> Tips(int generation, IReadOnlyList<TeamMember> team, IReadOnlyList<TeamTypeRow> rows,
        CoverageReport coverage, IReadOnlyList<TeamThreat> threats, StrategyFormat? format, IReadOnlyList<UsageEntry> usage,
        Func<SpeciesForm, string>? speciesName)
    {
        var tips = new List<TeamTip>();
        if (team.Count == 0) return tips;

        foreach (var row in rows.Where(r => r.IsHole).OrderByDescending(r => r.Weak))
            tips.Add(new TeamTip($"{row.Weak} de {team.Count} son débiles ante {TypeFacts.Name(row.Type)} y ninguno lo resiste.",
                $"Un ataque {TypeFacts.Name(row.Type)} amenaza a la mayor parte del equipo y no tiene un cambio seguro."));

        foreach (var row in rows.Where(r => !r.IsHole && r.Weak >= 3 && r.Weak * 2 > team.Count).OrderByDescending(r => r.Weak))
            tips.Add(new TeamTip($"{row.Weak} de {team.Count} son débiles frente a {TypeFacts.Name(row.Type)}.",
                (row.Resist + row.Immune) switch { 0 => "Nobody takes it well.", 1 => "Only 1 takes it well.", var well => $"Sólo {well} lo toma bien." }));

        if (coverage.HasAttacks && coverage.Resisted.Count + coverage.Immune.Count > 0)
        {
            var walls = coverage.Resisted.Concat(coverage.Immune).Select(TypeFacts.Name);
            tips.Add(new TeamTip($"Ningún ataque del equipo alcanza a {string.Join(", ", walls)} durante más de la mitad.",
                "Comprobado cada movimiento dañino de cada miembro, contra cada tipo."));
        }

        foreach (var member in team)
        {
            var attacks = member.Moves.Where(m => m.Damaging).ToList();
            if (member.Moves.Count > 0 && attacks.Count == 0)
                tips.Add(new TeamTip($"{member.Name} no tiene ningún movimiento de ataque.", "Only status moves: it cannot pressure anything by itself."));
            else if (attacks.Count > 0 && !attacks.Any(a => member.Types.Contains(a.Type)))
                tips.Add(new TeamTip($"{member.Name} no ejecuta ningún movimiento de su propio tipo.",
                    "Same-type moves hit 1.5 times as hard (STAB)."));
            if (generation >= 2 && string.IsNullOrEmpty(member.Item))
                tips.Add(new TeamTip($"{member.Name} no tiene ningún objeto.", "Every Pokémon can hold one item in battle."));
            if (member.Item is { } item && item.StartsWith("Choice ", StringComparison.Ordinal)
                && member.Moves.Any(m => m.Category == MoveCategory.Status && m.Move is not (271 or 415))) // Trick, Switcheroo
                tips.Add(new TeamTip($"{member.Name} retiene a {item} con un movimiento de estado.",
                    "A Choice item locks it into the first move it uses."));
            if (format is not null && usage.FirstOrDefault(u => u.Mon == member.Mon) is { Items.Count: > 0 } common
                && common.Items[0] is { Part: >= 0.4 } top && !string.Equals(top.Value, member.Item, StringComparison.OrdinalIgnoreCase))
                tips.Add(new TeamTip($"La mayoría de {format.Label} {member.Name} tienen {top.Value}; el tuyo tiene {member.Item ?? "nothing"}.",
                    string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{top.Part * 100:0}% de sus conjuntos en las cifras de uso.")));
        }

        if (threats.Count > 0)
        {
            var worst = threats[0];
            var name = speciesName?.Invoke(worst.Mon) ?? $"el Pokémon #{RankOf(usage, worst.Mon)}";
            tips.Add(new TeamTip($"Esté atento a {name} (#{RankOf(usage, worst.Mon)} en {format?.Label}): golpea a {worst.HitsSuperEffective.Count} suyos de manera súper efectiva.",
                "From its moves carried on a fifth or more of its sets."));
        }
        return tips;
    }

    private static int RankOf(IReadOnlyList<UsageEntry> usage, SpeciesForm mon) =>
        usage.FirstOrDefault(u => u.Mon == mon)?.Rank ?? 0;
}
