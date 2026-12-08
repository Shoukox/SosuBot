namespace SosuBot.Graphics.Models;

/// <summary>What a picture with a list of scores shows (/userbest, /lastbest, /last). Texts are already localized.</summary>
public sealed class ScoreListCardData
{
    /// <summary>«Best Performance».</summary>
    public required string Title { get; init; }

    /// <summary>How many scores the player has in all, shown next to the title.</summary>
    public int? Count { get; init; }

    public IReadOnlyList<ScoreListRow> Rows { get; init; } = [];
}

/// <summary>One score of the list.</summary>
public sealed class ScoreListRow
{
    /// <summary>
    /// The score's number, drawn as «#1» left of the grade: the same number the caption links the score by. When no
    /// row of the list has one, the list has no column for it.
    /// </summary>
    public int? Number { get; init; }

    /// <summary>XH, X, SH, S, A, B, C, D or F, as the osu! API writes it.</summary>
    public required string Rank { get; init; }

    public string Title { get; init; } = "";

    /// <summary>«by Groove Coverage».</summary>
    public string Artist { get; init; } = "";

    public string Difficulty { get; init; } = "";

    /// <summary>«15 months ago».</summary>
    public string When { get; init; } = "";

    public IReadOnlyList<ModBadge> Mods { get; init; } = [];
    public double AccuracyPercent { get; init; }

    /// <summary>Next to the accuracy: «508pp» of a weighted score, or the combo.</summary>
    public string Side { get; init; } = "";

    /// <summary>Under the accuracy: «weighted 95%», or the hits.</summary>
    public string Detail { get; init; } = "";

    /// <summary>The beatmap's star rating with the score's mods, left of the pp.</summary>
    public double? StarRating { get; init; }

    /// <summary>The beatmap's status (ranked, loved …, as the osu! API writes it) under the star rating.</summary>
    public string Status { get; init; } = "";

    public double? Pp { get; init; }

    /// <summary>The pp with a full combo, under <see cref="Pp" />.</summary>
    public double? FullComboPp { get; init; }

    /// <summary>The beatmap's cover, darkened behind the row; without a readable one the row is plain.</summary>
    public byte[]? Background { get; init; }
}

/// <summary>A mod as osu! draws it (<see cref="LazerIcons" />).</summary>
/// <param name="Color">The colour of the mod's type, as hex.</param>
/// <param name="Icon">The white glyph of the mod; without one the acronym is written instead.</param>
/// <param name="Extra">What stands next to the icon, such as a custom speed: «1.20x».</param>
/// <param name="Customised">Whether a setting of the mod differs from its default: osu! marks it with a cog.</param>
public sealed record ModBadge(string Acronym, string Color, byte[]? Icon = null, string Extra = "",
    bool Customised = false);
