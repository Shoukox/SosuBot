namespace SosuBot.Graphics.Models;

/// <summary>
/// The card a beatmap link is answered with in a chat that chose pictures: the beatmap as on the replay card, then the
/// pp of a few accuracies in each scoring system.
/// </summary>
public sealed class BeatmapCardData
{
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required string DifficultyName { get; init; }
    public required string Mapper { get; init; }

    /// <summary>ranked, approved, qualified, loved, pending, wip or graveyard, as the osu! API writes it.</summary>
    public required string Status { get; init; }

    public OsuGameMode Mode { get; init; }

    /// <summary>The beatmapset cover; a tinted gradient stands in when it is missing or unreadable.</summary>
    public byte[]? Background { get; init; }

    public int LengthSeconds { get; init; }
    public int MaxCombo { get; init; }
    public double Bpm { get; init; }
    public double CircleSize { get; init; }
    public double ApproachRate { get; init; }
    public double Drain { get; init; }
    public double OverallDifficulty { get; init; }
    public double StarRating { get; init; }
    /// <summary>The mods as osu! draws them, in the play's order.</summary>
    public IReadOnlyList<ModBadge> Mods { get; init; } = [];

    /// <summary>One row per scoring system, like "Lazer" and "Stable", each with its plays.</summary>
    public IReadOnlyList<PpPresetRow> Presets { get; init; } = [];
}

/// <summary>A row of the beatmap card: the scoring system and the pp of each accuracy in it.</summary>
public sealed record PpPresetRow(string Title, IReadOnlyList<PpPreset> Plays);

/// <param name="Pp"><c>null</c> when the play could not be evaluated, e.g. on a beatmap too long for it.</param>
public sealed record PpPreset(double AccuracyPercent, double? Pp);
