using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.PerformanceCalculator;
using ApiScore = OsuApi.BanchoV2.Models.Score;
using ApiScoreStatistics = OsuApi.BanchoV2.Models.ScoreStatistics;

namespace SosuBot.Calculators;

/// <summary>How osu! scores a play and works out its pp. Stable is what the Classic mod stands for.</summary>
public enum ScoringSystem
{
    Lazer,
    Stable
}

/// <summary>
/// One play of a beatmap for <see cref="PlayEvaluator" /> to evaluate: a score from the osu! API, a replay or a
/// hypothetical play. Build it with <see cref="FromScore" />, <see cref="FromReplay" /> or <see cref="Hypothetical" />.
/// </summary>
public sealed record Play
{
    private Play()
    {
    }

    public required Playmode Mode { get; init; }

    /// <summary>The mods of the play, with Classic when the play is scored as stable.</summary>
    public required Mod[] Mods { get; init; }

    /// <summary>Accuracy from 0 to 1 when the hit results are not known; the calculator generates them.</summary>
    public double? Accuracy { get; init; }

    public IReadOnlyDictionary<HitResult, int>? Statistics { get; init; }

    /// <summary>
    /// <c>maximum_statistics</c> of a submitted play. With them the statistics are taken as they are, the way the osu!
    /// servers do, so the pp match the website.
    /// </summary>
    public IReadOnlyDictionary<HitResult, int>? MaximumStatistics { get; init; }

    public int? Combo { get; init; }

    public bool Passed { get; init; } = true;

    /// <summary>
    /// The play may have failed without saying so (an osu!stable replay). <see cref="PlayEvaluator" /> counts it as
    /// failed when its hit results do not cover the whole beatmap.
    /// </summary>
    public bool MayHaveFailed { get; init; }

    /// <summary><c>legacy_total_score</c> of an osu!stable play; osu! uses it to estimate slider breaks.</summary>
    public long? LegacyTotalScore { get; init; }

    /// <summary>The pp the website awarded the play, if any. They take precedence over a calculation.</summary>
    public double? WebsitePp { get; init; }

    /// <summary>Whether the play was set on osu!stable, which counts the combo of mania long notes differently.</summary>
    public bool SetOnStable { get; init; }

    public ScoringSystem ScoringSystem => Mods.Any(mod => mod is ModClassic) ? ScoringSystem.Stable : ScoringSystem.Lazer;

    /// <summary>A score from the osu! API, fed to the calculator the way the osu! servers feed it.</summary>
    public static Play FromScore(ApiScore score, Playmode mode)
    {
        ArgumentNullException.ThrowIfNull(score);

        bool passed = score.Passed != false;
        // A passed score with maximum statistics goes through the same inputs osu! servers use, so the result matches
        // the pp on the website. Failed scores have no server pp and stay an estimate.
        bool submitted = passed && score.Statistics is not null && score.MaximumStatistics is not null;
        return new Play
        {
            Mode = mode,
            Mods = (score.Mods ?? []).ToOsuMods(mode),
            Accuracy = score.Accuracy,
            Statistics = score.Statistics is null
                ? null
                : submitted
                    ? score.Statistics.ToStatistics()
                    : ToLegacyHitStatistics(score.Statistics, mode),
            MaximumStatistics = submitted ? score.MaximumStatistics!.ToStatistics() : null,
            Combo = score.MaxCombo,
            Passed = passed,
            LegacyTotalScore = score.LegacyTotalScore is { } legacyScore and <= long.MaxValue ? (long)legacyScore : null,
            WebsitePp = score.Pp is { } pp && double.IsFinite(pp) ? pp : null,
            SetOnStable = score.LegacyScoreId > 0
        };
    }

    /// <summary>
    /// A replay file. <paramref name="fullResult" /> is the complete result osu!lazer keeps in the file or the osu!
    /// servers keep for the replay's id; without it the legacy counts of the replay are used. <paramref name="passed" />
    /// is what the file says about the play; <c>null</c> lets the evaluator tell a failed play by its hit results.
    /// A failed play is evaluated like a failed score in <c>/last</c>: on the part of the beatmap it got through.
    /// </summary>
    public static Play FromReplay(Playmode mode, Mod[] legacyMods, IReadOnlyDictionary<HitResult, int> legacyStatistics,
        int combo, bool setOnStable, ReplayFullResult? fullResult, bool? passed = null)
    {
        ArgumentNullException.ThrowIfNull(legacyMods);
        ArgumentNullException.ThrowIfNull(legacyStatistics);

        // A full result belongs to a passed play: osu!lazer and the osu! servers keep one only for those.
        if (passed == false)
            fullResult = null;

        return new Play
        {
            Mode = mode,
            Mods = fullResult?.Mods ?? legacyMods,
            Statistics = fullResult?.Statistics ?? legacyStatistics,
            MaximumStatistics = fullResult?.MaximumStatistics,
            LegacyTotalScore = fullResult?.LegacyTotalScore,
            Combo = combo,
            Passed = passed != false,
            MayHaveFailed = passed is null && fullResult is null,
            SetOnStable = setOnStable
        };
    }

    /// <summary>
    /// A play that was not set: <c>/calc</c>, the 99%/98% presets of a beatmap link or a question to Sonya. Either
    /// <paramref name="accuracy" /> or <paramref name="statistics" /> describes it; statistics may hold only misses.
    /// </summary>
    public static Play Hypothetical(Playmode mode, Mod[] mods, ScoringSystem scoringSystem, double? accuracy = null,
        IReadOnlyDictionary<HitResult, int>? statistics = null, int? combo = null)
    {
        ArgumentNullException.ThrowIfNull(mods);
        if (accuracy is null && statistics is null)
            throw new ArgumentException("A hypothetical play needs an accuracy or hit results.");

        Mod[] withoutClassic = mods.Where(mod => mod is not ModClassic).ToArray();
        return new Play
        {
            Mode = mode,
            Mods = scoringSystem == ScoringSystem.Stable
                ? [.. withoutClassic, OsuHelper.GetClassicMode(mode)]
                : withoutClassic,
            Accuracy = accuracy,
            Statistics = statistics,
            Combo = combo,
            SetOnStable = scoringSystem == ScoringSystem.Stable
        };
    }

    /// <summary>
    /// The hit results of a score the osu! servers did not process, for an estimate of its pp: the counts osu!stable
    /// shows (<see cref="Hits" />). In osu! slider ends and broken slider ticks stay as well, because they change pp.
    /// </summary>
    private static Dictionary<HitResult, int> ToLegacyHitStatistics(ApiScoreStatistics statistics, Playmode mode)
    {
        Dictionary<HitResult, int> hits = Hits.FromLegacy(Hits.Legacy(statistics.ToStatistics(), mode), mode);
        if (mode == Playmode.Osu)
        {
            hits[HitResult.LargeTickMiss] = statistics.LargeTickMiss;
            hits[HitResult.SliderTailHit] = statistics.SliderTailHit;
        }

        return hits;
    }
}

/// <summary>Everything osu! itself uses to work out the pp of a replay's play, unlike the legacy counts in the file.</summary>
public sealed record ReplayFullResult(
    IReadOnlyDictionary<HitResult, int> Statistics,
    IReadOnlyDictionary<HitResult, int> MaximumStatistics,
    Mod[] Mods,
    long? LegacyTotalScore);
