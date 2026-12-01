using SosuBot.PerformanceCalculator;

namespace SosuBot.Calculators;

public enum PlayEvaluationOutcome
{
    Evaluated,

    /// <summary>The beatmap is too long for the official calculator and rosu-pp refused it too.</summary>
    BeatmapTooLong,

    Failed
}

/// <summary>Everything the bot works out about one play on one beatmap. See <see cref="PlayEvaluator" />.</summary>
public sealed record PlayEvaluation
{
    public required PlayEvaluationOutcome Outcome { get; init; }

    /// <summary>
    /// Whether the play passed the beatmap. A play that may have failed without saying so (<see cref="Play.MayHaveFailed" />)
    /// counts as failed when its hit results do not cover the whole beatmap; its pp are then those of the part it got through.
    /// </summary>
    public bool Passed { get; init; } = true;

    /// <summary>pp of the play: the website's when it awarded any, otherwise calculated.</summary>
    public double? Pp { get; init; }

    /// <summary>Accuracy of the play from 0 to 1, as osu! works it out from the hit results.</summary>
    public double? Accuracy { get; init; }

    /// <summary>pp of the same play with every miss turned into the best hit result.</summary>
    public double? IfFcPp { get; init; }

    public double? IfFcAccuracy { get; init; }

    /// <summary>pp of the play's mods at 100% accuracy.</summary>
    public double? SsPp { get; init; }

    public double? StarRating { get; init; }

    /// <summary>The combo the beatmap allows for this play, counted the way the play's client counts it.</summary>
    public int? MaxCombo { get; init; }

    /// <summary>The most a standardised score can reach with the play's mods.</summary>
    public long? MaxScore { get; init; }

    /// <summary>
    /// The official calculator's result for the play's mods (difficulty attributes, playable CS/AR/OD/HP, generated
    /// hit results), or <c>null</c> when the beatmap was too long for it and rosu-pp evaluated the play.
    /// </summary>
    public PPCalculationResult? Official { get; init; }

    public bool IsEvaluated => Outcome == PlayEvaluationOutcome.Evaluated;

    internal static PlayEvaluation TooLong { get; } = new() { Outcome = PlayEvaluationOutcome.BeatmapTooLong };

    internal static PlayEvaluation NotEvaluated { get; } = new() { Outcome = PlayEvaluationOutcome.Failed };
}
