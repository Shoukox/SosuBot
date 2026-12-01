using Microsoft.Extensions.Logging.Abstractions;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using Xunit;
using ApiMod = OsuApi.BanchoV2.Models.Mod;
using ApiScore = OsuApi.BanchoV2.Models.Score;
using ApiScoreStatistics = OsuApi.BanchoV2.Models.ScoreStatistics;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>
/// The play evaluation module through its interface, on real beatmaps of set 572809 (one per mode, in
/// testdata/beatmaps) with the official calculator and rosu-pp behind it.
/// </summary>
public sealed class PlayEvaluatorTests : IDisposable
{
    private const int OsuBeatmap = 1500550, TaikoBeatmap = 1331036, CatchBeatmap = 1329034, ManiaBeatmap = 1213895;

    private readonly PPCalculator _official = new();
    private readonly PlayEvaluator _evaluator;

    public PlayEvaluatorTests()
    {
        _evaluator = new PlayEvaluator(_official, new RosuPerformanceCalculator(), new FixtureBeatmaps(),
            NullLogger<PlayEvaluator>.Instance);
    }

    public void Dispose() => _official.Dispose();

    public static TheoryData<int, Playmode> Beatmaps => new()
    {
        { OsuBeatmap, Playmode.Osu },
        { TaikoBeatmap, Playmode.Taiko },
        { CatchBeatmap, Playmode.Catch },
        { ManiaBeatmap, Playmode.Mania }
    };

    [Theory]
    [MemberData(nameof(Beatmaps))]
    public async Task AFullComboTurnsEveryMissIntoTheBestHitResult(int beatmapId, Playmode mode)
    {
        BeatmapExtended beatmap = FixtureBeatmaps.Describe(beatmapId);
        PlayEvaluation evaluation = await _evaluator.EvaluateAsync(
            Play.Hypothetical(mode, [], ScoringSystem.Lazer, accuracy: 0.95,
                statistics: new Dictionary<HitResult, int> { [HitResult.Miss] = 5 }), beatmap);

        Assert.True(evaluation.IsEvaluated);
        Assert.True(evaluation.IfFcAccuracy > evaluation.Accuracy, "the misses count as hits in the full combo");
        Assert.True(evaluation.IfFcPp >= evaluation.Pp);
        Assert.True(evaluation.SsPp >= evaluation.IfFcPp);
    }

    [Theory]
    [MemberData(nameof(Beatmaps))]
    public async Task LongBeatmapsGetTheSamePpFromRosu(int beatmapId, Playmode mode)
    {
        await AssertSamePpFromRosu(beatmapId, Play.Hypothetical(mode, Mods(mode, "HD"), ScoringSystem.Stable, accuracy: 0.97));
        await AssertSamePpFromRosu(beatmapId, Play.Hypothetical(mode, Mods(mode, "DT"), ScoringSystem.Lazer, accuracy: 0.93,
            statistics: new Dictionary<HitResult, int> { [HitResult.Miss] = 3 }));
    }

    private async Task AssertSamePpFromRosu(int beatmapId, Play play)
    {
        Playmode mode = play.Mode;
        BeatmapExtended beatmap = FixtureBeatmaps.Describe(beatmapId);
        BeatmapExtended longBeatmap = FixtureBeatmaps.Describe(beatmapId, objectsAtLeast: PlayEvaluator.OfficialObjectLimit(mode));

        PlayEvaluation official = await _evaluator.EvaluateAsync(play, beatmap);
        PlayEvaluation rosu = await _evaluator.EvaluateAsync(play, longBeatmap);

        Assert.NotNull(official.Official);
        Assert.Null(rosu.Official);
        Assert.Equal(official.Pp!.Value, rosu.Pp!.Value, 0.01);
        Assert.Equal(official.SsPp!.Value, rosu.SsPp!.Value, 0.01);
        Assert.Equal(official.StarRating!.Value, rosu.StarRating!.Value, 0.0001);
    }

    [Fact]
    public async Task RosuCountsTheComboOfLazerLongNotesLikeOsuLazer()
    {
        Play play = Play.Hypothetical(Playmode.Mania, [], ScoringSystem.Lazer, accuracy: 1);
        PlayEvaluation official = await _evaluator.EvaluateAsync(play, FixtureBeatmaps.Describe(ManiaBeatmap));
        PlayEvaluation rosu = await _evaluator.EvaluateAsync(play,
            FixtureBeatmaps.Describe(ManiaBeatmap, objectsAtLeast: PlayEvaluator.OfficialObjectLimit(Playmode.Mania)));

        Assert.Equal(official.MaxCombo, rosu.MaxCombo);
    }

    [Fact]
    public async Task ModsRosuCannotTakeLeaveALongBeatmapUnevaluated()
    {
        Play play = Play.Hypothetical(Playmode.Osu, Mods(Playmode.Osu, "DA"), ScoringSystem.Lazer, accuracy: 1);
        PlayEvaluation evaluation = await _evaluator.EvaluateAsync(play,
            FixtureBeatmaps.Describe(OsuBeatmap, objectsAtLeast: PlayEvaluator.OfficialObjectLimit(Playmode.Osu)));

        Assert.Equal(PlayEvaluationOutcome.BeatmapTooLong, evaluation.Outcome);
    }

    [Fact]
    public async Task TheWebsitesPpWinOverACalculation()
    {
        var score = new ApiScore
        {
            BeatmapId = OsuBeatmap,
            Accuracy = 0.98f,
            MaxCombo = 100,
            Passed = true,
            Pp = 123.4f,
            Mods = [new ApiMod { Acronym = "HD" }],
            Statistics = new ApiScoreStatistics { Great = 100, Ok = 4 },
            MaximumStatistics = new ApiScoreStatistics { Great = 104 }
        };

        PlayEvaluation evaluation = await _evaluator.EvaluateAsync(Play.FromScore(score, Playmode.Osu),
            FixtureBeatmaps.Describe(OsuBeatmap));

        Assert.Equal(123.4f, evaluation.Pp!.Value, 0.0001);
        Assert.NotNull(evaluation.IfFcPp);
    }

    [Fact]
    public void TheStableScoringSystemIsTheClassicMod()
    {
        Play stable = Play.Hypothetical(Playmode.Taiko, Mods(Playmode.Taiko, "HR"), ScoringSystem.Stable, accuracy: 1);
        Play lazer = Play.Hypothetical(Playmode.Taiko, stable.Mods, ScoringSystem.Lazer, accuracy: 1);

        Assert.Equal(ScoringSystem.Stable, stable.ScoringSystem);
        Assert.Contains(stable.Mods, mod => mod is ModClassic);
        Assert.Equal(ScoringSystem.Lazer, lazer.ScoringSystem);
        Assert.DoesNotContain(lazer.Mods, mod => mod is ModClassic);
    }

    [Theory]
    [InlineData(Playmode.Mania, true, 3, 5597, 5834, 5834)] // stable long notes give more combo
    [InlineData(Playmode.Mania, false, 3, 5597, 5834, 5597)] // lazer long notes give exactly 2
    [InlineData(Playmode.Mania, true, 0, 900, 700, 900)] // the API's combo is for the osu! beatmap
    [InlineData(Playmode.Mania, true, 3, 5597, null, 5597)]
    [InlineData(Playmode.Osu, true, 0, 2695, 2695, 2695)]
    [InlineData(Playmode.Osu, false, 0, null, 2695, 2695)]
    public void MaximumComboFollowsTheClientThatSetThePlay(Playmode mode, bool stable, int beatmapMode,
        int? calculated, int? api, int expected) =>
        Assert.Equal(expected, PlayEvaluator.MaximumCombo(mode, stable, beatmapMode, calculated, api));

    [Theory]
    [InlineData("", 1_000_000)]
    [InlineData("CL", 1_000_000)]
    public void NoModPlaysTopOutAtAMillion(string mods, long expected) =>
        Assert.Equal(expected, PlayEvaluator.MaxStandardisedScore(Playmode.Osu, Difficulty, Mods(Playmode.Osu, mods)));

    [Fact]
    public void ModsMoveTheMaximumScoreByTheirMultipliers()
    {
        Assert.True(PlayEvaluator.MaxStandardisedScore(Playmode.Osu, Difficulty, Mods(Playmode.Osu, "HD")) > 1_000_000);
        Assert.True(PlayEvaluator.MaxStandardisedScore(Playmode.Osu, Difficulty, Mods(Playmode.Osu, "EZ")) < 1_000_000);
    }

    private static readonly osu.Game.Beatmaps.BeatmapDifficulty Difficulty = new()
    {
        CircleSize = 4, ApproachRate = 9, OverallDifficulty = 8, DrainRate = 5
    };

    public static TheoryData<int, Playmode, string, string, string> ReplayHitResults => new()
    {
        // The counts of a full play: every object in osu! and taiko, fruits, droplets and tiny droplets in catch, and in
        // mania every note with long notes counted once with Classic (stable) and twice without (osu!lazer).
        // The keys are those ReplayFile reads for each mode.
        { OsuBeatmap, Playmode.Osu, "CL", "Great=100 Ok=3 Meh=0 Miss=1", "Great=50 Ok=0 Meh=0 Miss=0" },
        { TaikoBeatmap, Playmode.Taiko, "CL", "Great=129 Ok=0 Miss=1", "Great=60 Ok=2 Miss=0" },
        {
            CatchBeatmap, Playmode.Catch, "CL", "Great=236 LargeTickHit=15 SmallTickHit=280 SmallTickMiss=4 Miss=1",
            "Great=100 LargeTickHit=5 SmallTickHit=90 SmallTickMiss=0 Miss=0"
        },
        { ManiaBeatmap, Playmode.Mania, "CL", Mania(240, 4), Mania(200, 0) },
        // The calculator cuts a failed play by objects, not judgements, so a lazer mania play that stopped at 244 of 296
        // judgements would still get the whole beatmap: stop it well before that.
        { ManiaBeatmap, Playmode.Mania, "", Mania(290, 6), Mania(150, 0) }
    };

    private static string Mania(int perfect, int great) => $"Perfect={perfect} Great={great} Good=0 Ok=0 Meh=0 Miss=0";

    [Theory]
    [MemberData(nameof(ReplayHitResults))]
    public async Task AReplayThatStopsBeforeTheEndOfTheBeatmapFailed(int beatmapId, Playmode mode, string mods,
        string full, string stopped)
    {
        BeatmapExtended beatmap = FixtureBeatmaps.Describe(beatmapId);

        PlayEvaluation passed = await _evaluator.EvaluateAsync(Replay(full), beatmap);
        PlayEvaluation failed = await _evaluator.EvaluateAsync(Replay(stopped), beatmap);
        PlayEvaluation sameHitsAsIfPassed = await _evaluator.EvaluateAsync(Replay(stopped, passedForSure: true), beatmap);

        Assert.True(passed.Passed);
        Assert.NotNull(passed.Pp);
        Assert.False(failed.Passed);
        Assert.True(sameHitsAsIfPassed.Passed);
        // A failed play is worth the part of the beatmap it got through, like a failed score in /last, not the whole
        // beatmap with what it hit.
        Assert.NotNull(failed.Pp);
        Assert.NotEqual(sameHitsAsIfPassed.Pp, failed.Pp);

        Play Replay(string results, bool? passedForSure = null) => Play.FromReplay(mode, Mods(mode, mods),
            Statistics(results), combo: 40, setOnStable: mods == "CL", fullResult: null, passedForSure);
    }

    [Fact]
    public async Task OnlyAPlayThatMayHaveFailedIsCheckedForFailing()
    {
        BeatmapExtended beatmap = FixtureBeatmaps.Describe(OsuBeatmap);

        PlayEvaluation hypothetical = await _evaluator.EvaluateAsync(
            Play.Hypothetical(Playmode.Osu, [], ScoringSystem.Lazer, statistics: Statistics("Miss=2")), beatmap);
        PlayEvaluation knownToPass = await _evaluator.EvaluateAsync(
            Play.FromReplay(Playmode.Osu, [], Statistics("Great=50 Ok=0 Meh=0 Miss=0"), 40, setOnStable: false, null,
                passed: true), beatmap);

        Assert.True(hypothetical.Passed);
        Assert.True(knownToPass.Passed);
    }

    private static Dictionary<HitResult, int> Statistics(string results) => results
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(pair => pair.Split('='))
        .ToDictionary(pair => Enum.Parse<HitResult>(pair[0]), pair => int.Parse(pair[1]));

    private static Mod[] Mods(Playmode mode, string acronyms)
    {
        Assert.True(acronyms.TryParseMods(mode, out Mod[] mods), $"{acronyms} parses");
        return mods;
    }
}
