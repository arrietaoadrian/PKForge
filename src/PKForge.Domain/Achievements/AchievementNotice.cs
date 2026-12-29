namespace PKForge.Domain.Achievements;

/// <summary>
/// One unlock notice: the whole of it as a sentence (<paramref name="Text"/>, what a screen reader
/// says), and what its award draws: the tier's metal, a small caption over a title, the item on the
/// badge, and the rewards that came with it.
/// </summary>
public sealed record AchievementNoticeLine(
    string Text, AchievementTier Tier, string Caption, string Title, string Icon, IReadOnlyList<AchievementReward> Rewards)
{
    /// <summary>The words on the reward's tag ("Gengar theme", "2 rewards"), or null without a reward.</summary>
    public string? RewardTag => Rewards.Count switch
    {
        0 => null,
        1 => Rewards[0].Name,
        _ => $"{Rewards.Count} recompensas",
    };
}

/// <summary>
/// What an evaluation says on screen, as short awards under the status strip: one per
/// achievement earned, or a single line when there are more than two, when the catalog grew,
/// or on the very first evaluation (everything earned so far, said once). A reward the unlocks
/// completed is said on the same line ("Achievement: Shadow Friend · Gengar theme unlocked").
/// </summary>
public static class AchievementNotice
{
    /// <summary>More unlocks than this at once become one line.</summary>
    public const int MaxSingles = 2;

    public static IReadOnlyList<AchievementNoticeLine> Lines(AchievementEvaluation evaluation)
    {
        ArgumentNullException.ThrowIfNull(evaluation);
        var earned = evaluation.Unlocked;
        var top = earned.Count == 0 ? AchievementTier.Bronze : earned.Max(u => u.Definition.Tier);
        // A summary wears the badge of the best achievement in it.
        AchievementNoticeLine Summary(string text, string title) => new(text + Rewards(evaluation.Rewards), top, "ACHIEVEMENTS", title,
            earned.FirstOrDefault(u => u.Definition.Tier == top)?.Definition.Icon ?? AchievementCatalog.FallbackIcon, evaluation.Rewards);
        if (evaluation.FirstRun)
            return earned.Count == 0 ? [] : [Summary(Count(earned.Count, "achievement") + " ya ganado", $"{earned.Count} ya ganado")];
        if (evaluation.NewInCatalog > 0)
            return [Summary($"{Count(evaluation.NewInCatalog, "nuevo logro")}, {evaluation.NewAlreadyEarned} ya ganado",
                evaluation.NewAlreadyEarned > 0 ? $"{evaluation.NewInCatalog} nuevo, {evaluation.NewAlreadyEarned} ganado" : $"{evaluation.NewInCatalog} nuevo")];
        if (earned.Count > MaxSingles)
            return [Summary(Count(earned.Count, "achievement") + " unlocked", $"{earned.Count} desbloqueado")];
        // Each reward on the line of the last unlock it asked for.
        var lines = new List<AchievementNoticeLine>();
        for (var i = 0; i < earned.Count; i++)
        {
            var definition = earned[i].Definition;
            var id = definition.Id;
            var mine = evaluation.Rewards.Where(r => r.Requires.Contains(id, StringComparer.Ordinal)
                && !earned.Skip(i + 1).Any(later => r.Requires.Contains(later.Definition.Id, StringComparer.Ordinal))).ToList();
            lines.Add(new("Logro: " + definition.Title + Rewards(mine), definition.Tier,
                "LOGRO " + TierName(definition.Tier), definition.Title, definition.Icon, mine));
        }
        return lines;
    }

    /// <summary>" · Gengar theme unlocked", " · 2 rewards unlocked", or nothing.</summary>
    private static string Rewards(IReadOnlyList<AchievementReward> rewards) => rewards.Count switch
    {
        0 => "",
        1 => $" · {rewards[0].Name} desbloqueado",
        _ => $" · {rewards.Count} recompensas desbloqueadas",
    };

    private static string Count(int n, string noun) => Words.Count(n, noun);

    private static string TierName(AchievementTier tier) => tier switch
    {
        AchievementTier.Bronze => "BRONCE",
        AchievementTier.Silver => "PLATA",
        AchievementTier.Gold => "ORO",
        _ => "PLATINO",
    };
}
