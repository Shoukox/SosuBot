using Microsoft.Extensions.Logging;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.PerformanceCalculator;
using GameMod = osu.Game.Rulesets.Mods.Mod;
using Ruleset = osu.Game.Rulesets.Ruleset;

namespace SosuBot.Calculators;

/// <summary>
/// Evaluates a play on a beatmap: pp of the play, if-FC and SS, the beatmap's maximum combo and score with the play's
/// mods. Every command, card and tool that shows pp goes through here, so these rules live in one place.
/// </summary>
/// <remarks>
/// Below the object limit of the play's mode (<see cref="OfficialObjectLimit" />) the official osu! calculator works the
/// pp out; above it rosu-pp does, because the official calculator's memory grows with the beatmap
/// (docs/adr/0001-long-beatmaps-use-rosu-pp.md).
/// </remarks>
public sealed class PlayEvaluator(
    IPerformanceCalculator officialCalculator,
    RosuPerformanceCalculator rosuCalculator,
    IBeatmapFileSource beatmapFiles,
    ILogger<PlayEvaluator> logger)
{
    /// <summary>
    /// Hit objects of a beatmap above which the official calculator would need more than about 230 MB, measured on
    /// osu! 2026.1124: about 7 KB per object in osu!, 9.5 KB in catch, 5.5 KB in taiko (converts) and 2 KB in mania.
    /// </summary>
    public static int OfficialObjectLimit(Playmode mode) => mode switch
    {
        Playmode.Osu => 32_000,
        Playmode.Taiko => 40_000,
        Playmode.Catch => 24_000,
        _ => 80_000
    };

    public async Task<PlayEvaluation> EvaluateAsync(Play play, BeatmapExtended beatmap,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(play);
        ArgumentNullException.ThrowIfNull(beatmap);
        if (beatmap.Id is not { } beatmapId)
            return PlayEvaluation.NotEvaluated;

        try
        {
            byte[] file;
            await using (Stream stream = await beatmapFiles.OpenAsync(beatmapId, beatmap.Checksum, cancellationToken))
            {
                using var copy = new MemoryStream();
                await stream.CopyToAsync(copy, cancellationToken);
                file = copy.ToArray();
            }

            int objects = (beatmap.CountCircles ?? 0) + (beatmap.CountSliders ?? 0) + (beatmap.CountSpinners ?? 0);
            return objects >= OfficialObjectLimit(play.Mode)
                ? EvaluateWithRosu(play, beatmap, file)
                : await EvaluateWithOfficialAsync(play, beatmap, file, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not evaluate a play on beatmap {BeatmapId}", beatmapId);
            return PlayEvaluation.NotEvaluated;
        }
    }

    private async Task<PlayEvaluation> EvaluateWithOfficialAsync(Play play, BeatmapExtended beatmap, byte[] file,
        CancellationToken cancellationToken)
    {
        PPCalculationResult? perfect = await CalculateAsync(1, passed: true, combo: null, statistics: null,
            maximumStatistics: null, legacyTotalScore: null);
        bool passed = play.Passed && !(play.MayHaveFailed && play.Statistics is not null && perfect is not null &&
                                       JudgedResults(play.Mode, play.Statistics) <
                                       JudgedResults(play.Mode, perfect.ScoreStatistics));

        // The website's pp are the truth; the play is only calculated when they are missing or the hit results are
        // needed to build its full combo.
        PPCalculationResult? played = play.WebsitePp is null || play.Statistics is null
            ? await CalculateAsync(play.Accuracy, passed, play.Combo, play.Statistics, play.MaximumStatistics,
                play.LegacyTotalScore)
            : null;

        // Submitted hit results are complete; otherwise the ones the calculator generated for the play are, while the
        // play's own may hold only misses.
        IReadOnlyDictionary<HitResult, int>? playStatistics = play.MaximumStatistics is not null
            ? play.Statistics
            : played?.ScoreStatistics ?? play.Statistics;
        IReadOnlyDictionary<HitResult, int>? fullComboStatistics =
            FullComboStatistics(play.Mode, playStatistics, play.MaximumStatistics);
        PPCalculationResult? fullCombo = await CalculateAsync(
            fullComboStatistics is null ? play.Accuracy ?? played?.CalculatedAccuracy ?? 1 : null, passed: true,
            combo: null, fullComboStatistics, play.MaximumStatistics, legacyTotalScore: null);

        PPCalculationResult? any = played ?? fullCombo ?? perfect;
        if (any is null)
            return PlayEvaluation.NotEvaluated;

        return new PlayEvaluation
        {
            Outcome = PlayEvaluationOutcome.Evaluated,
            Passed = passed,
            Pp = play.WebsitePp ?? played?.PP,
            Accuracy = played?.CalculatedAccuracy ?? play.Accuracy,
            IfFcPp = fullCombo?.PP,
            IfFcAccuracy = fullCombo?.CalculatedAccuracy,
            SsPp = perfect?.PP,
            StarRating = any.DifficultyAttributes.StarRating,
            MaxCombo = MaximumCombo(play.Mode, play.SetOnStable, beatmap.ModeInt, any.BeatmapMaxCombo, beatmap.MaxCombo),
            MaxScore = MaxScore(play, beatmap),
            Official = any
        };

        Task<PPCalculationResult?> CalculateAsync(double? accuracy, bool passed, int? combo,
            IReadOnlyDictionary<HitResult, int>? statistics, IReadOnlyDictionary<HitResult, int>? maximumStatistics,
            long? legacyTotalScore)
        {
            return officialCalculator.CalculatePpAsync(beatmap.Id!.Value, new MemoryStream(file, writable: false),
                accuracy, passed, combo, play.Mods,
                statistics is null ? null : new Dictionary<HitResult, int>(statistics), (int)play.Mode,
                cancellationToken,
                maximumStatistics is null ? null : new Dictionary<HitResult, int>(maximumStatistics),
                legacyTotalScore);
        }
    }

    private PlayEvaluation EvaluateWithRosu(Play play, BeatmapExtended beatmap, byte[] file)
    {
        if (!RosuRequests.TryGetMods(play.Mods, out ulong mods, out double? clockRate))
            return PlayEvaluation.TooLong;

        try
        {
            PerformanceResult perfect = Calculate(RosuRequests.Create(play, mods, clockRate, statistics: null,
                accuracy: 1, combo: null, passed: true, legacyTotalScore: null));
            // Without a combo the official calculator and osu-tools take the beatmap's maximum, while rosu-pp would
            // take off a combo for every miss. osu!mania pp do not depend on the combo.
            int? maximumCombo = play.Mode == Playmode.Mania ? null : (int)perfect.MaxCombo;

            PerformanceResult? played = play.WebsitePp is null || play.Statistics is null
                ? Calculate(RosuRequests.Create(play, mods, clockRate, play.Statistics, play.Accuracy,
                    play.Combo ?? maximumCombo, play.Passed, play.LegacyTotalScore))
                : null;

            IReadOnlyDictionary<HitResult, int>? fullComboStatistics = RosuRequests.HasAllHitResults(play.Mode, play.Statistics)
                ? FullComboStatistics(play.Mode, play.Statistics, play.MaximumStatistics)
                : null;
            PerformanceResult fullCombo = Calculate(RosuRequests.Create(play, mods, clockRate, fullComboStatistics,
                fullComboStatistics is null ? play.Accuracy ?? 1 : null, maximumCombo, passed: true,
                legacyTotalScore: null));

            // rosu-pp counts the combo of mania long notes like osu!stable; osu!lazer counts their head and tail.
            int calculatedCombo = play.Mode == Playmode.Mania && !play.SetOnStable &&
                                  beatmap.ModeInt == (int)Playmode.Mania && beatmap.CountCircles is { } notes &&
                                  beatmap.CountSliders is { } longNotes
                ? notes + 2 * longNotes
                : (int)perfect.MaxCombo;

            return new PlayEvaluation
            {
                Outcome = PlayEvaluationOutcome.Evaluated,
                Passed = play.Passed,
                Pp = play.WebsitePp ?? played?.PerformancePoints,
                Accuracy = played is null ? play.Accuracy : played.CalculatedAccuracy / 100,
                IfFcPp = fullCombo.PerformancePoints,
                IfFcAccuracy = fullCombo.CalculatedAccuracy / 100,
                SsPp = perfect.PerformancePoints,
                StarRating = perfect.StarRating,
                MaxCombo = MaximumCombo(play.Mode, play.SetOnStable, beatmap.ModeInt, calculatedCombo, beatmap.MaxCombo),
                MaxScore = MaxScore(play, beatmap)
            };
        }
        catch (Exception exception) when (exception is RosuNativeException or ArgumentException)
        {
            // rosu-pp refuses beatmaps its suspicion check flags; the official calculator would need too much memory.
            logger.LogInformation(exception, "rosu-pp could not evaluate a play on beatmap {BeatmapId}", beatmap.Id);
            return PlayEvaluation.TooLong;
        }

        PerformanceResult Calculate(PerformanceRequest request)
        {
            try
            {
                return rosuCalculator.Calculate(file, request);
            }
            catch (RosuNativeException exception) when (request.Mode == GameMode.Mania && request.Combo is not null &&
                                                        exception.Message.Contains("Combo", StringComparison.OrdinalIgnoreCase))
            {
                // mania pp do not depend on the combo, and rosu-pp counts long notes differently from osu!lazer.
                return rosuCalculator.Calculate(file, request with { Combo = null });
            }
        }
    }

    /// <summary>
    /// The hit results of the same play with every miss turned into the best hit result: misses into the mode's top
    /// judgement, missed ticks into hit ticks, and all slider ends hit.
    /// </summary>
    internal static IReadOnlyDictionary<HitResult, int>? FullComboStatistics(Playmode mode,
        IReadOnlyDictionary<HitResult, int>? statistics, IReadOnlyDictionary<HitResult, int>? maximumStatistics)
    {
        if (statistics is null)
            return null;

        HitResult best = mode == Playmode.Mania ? HitResult.Perfect : HitResult.Great;
        var result = new Dictionary<HitResult, int>(statistics);
        MoveInto(HitResult.Miss, best);
        MoveInto(HitResult.LargeTickMiss, HitResult.LargeTickHit);
        MoveInto(HitResult.SmallTickMiss, HitResult.SmallTickHit);
        if (maximumStatistics?.GetValueOrDefault(HitResult.SliderTailHit) is > 0 and var sliderEnds)
            result[HitResult.SliderTailHit] = sliderEnds;
        return result;

        void MoveInto(HitResult from, HitResult to)
        {
            if (result.GetValueOrDefault(from) is not (> 0 and var count))
                return;
            result[to] = result.GetValueOrDefault(to) + count;
            result[from] = 0;
        }
    }

    /// <summary>
    /// How many judgements a play's legacy hit counts stand for: every object in osu!, taiko and mania (in mania a long
    /// note is two in osu!lazer and one with Classic, as the calculator counts it), every fruit and droplet in catch.
    /// A perfect play on the same beatmap with the same mods has all of them, so a replay with fewer did not finish.
    /// </summary>
    internal static int JudgedResults(Playmode mode, IReadOnlyDictionary<HitResult, int> statistics)
    {
        HitResult[] judged = mode switch
        {
            Playmode.Taiko => [HitResult.Great, HitResult.Ok, HitResult.Miss],
            Playmode.Catch =>
            [
                HitResult.Great, HitResult.LargeTickHit, HitResult.SmallTickHit, HitResult.SmallTickMiss, HitResult.Miss
            ],
            Playmode.Mania =>
            [
                HitResult.Perfect, HitResult.Great, HitResult.Good, HitResult.Ok, HitResult.Meh, HitResult.Miss
            ],
            _ => [HitResult.Great, HitResult.Ok, HitResult.Meh, HitResult.Miss]
        };
        return judged.Sum(result => statistics.GetValueOrDefault(result));
    }

    /// <summary>
    /// The combo a play could reach. In osu!mania a long note gives exactly 2 combo in osu!lazer, which is what the
    /// calculator counts, and more in osu!stable, which is what the osu! API reports for the beatmap. The API's number
    /// describes the beatmap in its own mode, so it says nothing about a mania conversion of another mode's beatmap.
    /// </summary>
    public static int MaximumCombo(Playmode mode, bool setOnStable, int? beatmapMode, int? calculatedCombo, int? apiCombo)
    {
        bool stableMania = mode == Playmode.Mania && setOnStable && beatmapMode == (int)Playmode.Mania;
        return (stableMania ? apiCombo ?? calculatedCombo : calculatedCombo ?? apiCombo) ?? 0;
    }

    /// <summary>
    /// 1,000,000 times the score multiplier of the mods, the most a standardised score can reach with them. osu!lazer
    /// works the multiplier out per ruleset and beatmap (<see cref="Ruleset.CreateScoreMultiplierCalculator" />), so
    /// <see cref="GameMod.ScoreMultiplier" /> alone is always 1. Classic is left out: it only changes how a score is
    /// shown, not its standardised value.
    /// </summary>
    public static long MaxStandardisedScore(Playmode mode, IBeatmapDifficultyInfo difficulty, IEnumerable<GameMod> mods)
    {
        GameMod[] scoredMods = mods.Where(mod => mod.Acronym != "CL").ToArray();
        var context = new ScoreMultiplierContext(difficulty, new ScoreInfo { Mods = scoredMods });
        return (long)Math.Round(1_000_000 *
                                OsuRulesets.Of(mode).CreateScoreMultiplierCalculator(context).CalculateFor(scoredMods));
    }

    private long? MaxScore(Play play, BeatmapExtended beatmap)
    {
        try
        {
            return MaxStandardisedScore(play.Mode, new BeatmapDifficulty
            {
                CircleSize = beatmap.CS ?? 5,
                ApproachRate = beatmap.AR ?? 5,
                OverallDifficulty = beatmap.Accuracy ?? 5,
                DrainRate = beatmap.Drain ?? 5
            }, play.Mods);
        }
        catch (Exception exception)
        {
            // Without the maximum a score bar is simply full.
            logger.LogWarning(exception, "Could not work out the maximum score on beatmap {BeatmapId}", beatmap.Id);
            return null;
        }
    }
}
