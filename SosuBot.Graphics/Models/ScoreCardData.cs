namespace SosuBot.Graphics.Models;

/// <summary>What the /scorep picture shows over the beatmap's background: the statistics of one score.</summary>
public sealed class ScoreCardData
{
    /// <summary>The beatmap's background; the picture takes its size. A gradient stands in when it is unreadable.</summary>
    public byte[]? Background { get; init; }

    public OsuGameMode Mode { get; init; }

    /// <summary>The beatmap's title, in the top left corner.</summary>
    public string Title { get; init; } = "";

    /// <summary>The difficulty's name, under the title.</summary>
    public string Version { get; init; } = "";

    /// <summary>The star rating with the score's mods, in the top right corner.</summary>
    public double? StarRating { get; init; }

    /// <summary>The beatmap's status (ranked, loved …, as the osu! API writes it) under the stars; empty hides it.</summary>
    public string Status { get; init; } = "";

    /// <summary>How much of the beatmap a failed score got through, 0–100, under the stars and the status; <c>null</c> hides it.</summary>
    public double? CompletionPercent { get; init; }

    /// <summary>XH, X, SH, S, A, B, C, D or F, as the osu! API writes it.</summary>
    public required string Rank { get; init; }

    /// <summary>The mods as osu! draws them, in the play's order.</summary>
    public IReadOnlyList<ModBadge> Mods { get; init; } = [];

    public long Score { get; init; }

    /// <summary>The highest standardised score with these mods; the bar through the score ends there.</summary>
    public long? MaxScore { get; init; }

    public double AccuracyPercent { get; init; }
    public int Combo { get; init; }
    public int MaxCombo { get; init; }
    public double? Pp { get; init; }
    public double? FullComboPp { get; init; }
    public double? PerfectPp { get; init; }

    /// <summary>Hit counts in display order, like ("300", 312) or ("Miss", 7).</summary>
    public IReadOnlyList<(string Label, int Count)> Hits { get; init; } = [];
}
