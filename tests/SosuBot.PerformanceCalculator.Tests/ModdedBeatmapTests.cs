using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>A beatmap's CS/AR/OD/HP, BPM and length with mods, as osu! shows them.</summary>
public sealed class ModdedBeatmapTests : IDisposable
{
    private readonly PPCalculator _official = new();

    public void Dispose() => _official.Dispose();

    private static BeatmapExtended Beatmap(Playmode mode = Playmode.Osu) => new()
    {
        Id = 1, ModeInt = (int)mode, CS = 4, AR = 9, Accuracy = 8, Drain = 5, BPM = 180, TotalLength = 120,
        HitLength = 90, CountCircles = 300, CountSliders = 150, CountSpinners = 2
    };

    [Theory]
    [InlineData(Playmode.Osu, "", 4, 9, 8, 5, 180, 120)]
    [InlineData(Playmode.Osu, "DT", 4, 10.333, 9.778, 5, 270, 80)]
    [InlineData(Playmode.Osu, "HT", 4, 7.667, 6.222, 5, 135, 160)]
    [InlineData(Playmode.Osu, "HR", 5.2, 10, 10, 7, 180, 120)]
    [InlineData(Playmode.Osu, "EZ", 2, 4.5, 4, 2.5, 180, 120)]
    [InlineData(Playmode.Osu, "HRDT", 5.2, 11, 11.111, 7, 270, 80)]
    [InlineData(Playmode.Catch, "HR", 5.2, 10, 10, 7, 180, 120)]
    [InlineData(Playmode.Catch, "DT", 4, 10.333, 8, 5, 270, 80)]
    public void ModsChangeTheNumbersTheWayOsuShowsThem(Playmode mode, string mods, double cs, double ar, double od,
        double hp, double bpm, int length)
    {
        ModdedBeatmap modded = ModdedBeatmap.Of(Beatmap(mode), mode, Mods(mode, mods));

        Assert.Equal(cs, modded.CircleSize, 2);
        Assert.Equal(ar, modded.ApproachRate, 2);
        Assert.Equal(od, modded.OverallDifficulty, 2);
        Assert.Equal(hp, modded.DrainRate, 2);
        Assert.Equal(bpm, modded.Bpm, 2);
        Assert.Equal(length, modded.LengthSeconds);
    }

    [Fact]
    public void CustomSpeedsAndDifficultyAdjustAreKept()
    {
        var doubleTime = new OsuModDoubleTime();
        doubleTime.SpeedChange.Value = 1.3;
        var adjust = new OsuModDifficultyAdjust();
        adjust.ApproachRate.Value = 7;

        ModdedBeatmap modded = ModdedBeatmap.Of(Beatmap(), Playmode.Osu, [doubleTime, adjust]);

        Assert.Equal(1.3, modded.Rate, 6);
        Assert.Equal(234, modded.Bpm, 2);
        Assert.Equal(69, modded.HitLengthSeconds);
        // AR 7 is 1200 - 2 * 150 = 900 ms; at 1.3x it is 692 ms, which is AR 8.38.
        Assert.Equal(8.385, modded.ApproachRate, 2);
    }

    [Theory]
    [InlineData("HR")]
    [InlineData("EZ")]
    public void ManiaKeepsItsKeys(string mods)
    {
        // The calculator halves or raises CS internally; osu! still shows 7K.
        BeatmapExtended mania = Beatmap(Playmode.Mania);
        mania.CS = 7;

        Assert.Equal(7, ModdedBeatmap.Of(mania, Playmode.Mania, Mods(Playmode.Mania, mods)).CircleSize, 2);
    }

    [Theory]
    [InlineData(1500550, Playmode.Osu, "HDHR")]
    [InlineData(1500550, Playmode.Osu, "EZ")]
    [InlineData(1331036, Playmode.Taiko, "HR")]
    [InlineData(1329034, Playmode.Catch, "HR")]
    public async Task DifficultyModsGiveTheOfficialCalculatorsNumbers(int beatmapId, Playmode mode, string acronyms)
    {
        (PPCalculationResult official, ModdedBeatmap modded) = await BothAsync(beatmapId, mode, acronyms);

        Assert.Equal(official.CS, modded.CircleSize, 3);
        Assert.Equal(official.AR, modded.ApproachRate, 3);
        Assert.Equal(official.OD, modded.OverallDifficulty, 3);
        Assert.Equal(official.HP, modded.DrainRate, 3);
    }

    [Theory]
    [InlineData(1500550, Playmode.Osu, "HDDT")]
    [InlineData(1331036, Playmode.Taiko, "HT")]
    [InlineData(1329034, Playmode.Catch, "DT")]
    public async Task RateModsAlsoMoveApproachRateAndOverallDifficultyUnlikeTheCalculatorsNumbers(int beatmapId,
        Playmode mode, string acronyms)
    {
        (PPCalculationResult official, ModdedBeatmap modded) = await BothAsync(beatmapId, mode, acronyms);

        Assert.Equal(official.SpeedChangeFactor, modded.Rate, 6);
        Assert.Equal(official.CS, modded.CircleSize, 3);
        // The calculator reports AR and OD before the rate; osu! shows them after it.
        Assert.NotEqual(official.AR + official.OD, modded.ApproachRate + modded.OverallDifficulty, 3);
    }

    private async Task<(PPCalculationResult Official, ModdedBeatmap Modded)> BothAsync(int beatmapId, Playmode mode,
        string acronyms)
    {
        BeatmapExtended beatmap = FromFile(beatmapId);
        Mod[] mods = Mods(mode, acronyms);
        var evaluator = new PlayEvaluator(_official, new RosuPerformanceCalculator(), new FileBeatmaps(),
            NullLogger<PlayEvaluator>.Instance);

        PlayEvaluation evaluation = await evaluator.EvaluateAsync(
            Play.Hypothetical(mode, mods, ScoringSystem.Lazer, accuracy: 0.98), beatmap);
        return (evaluation.Official!, ModdedBeatmap.Of(beatmap, mode, mods));
    }

    private static Mod[] Mods(Playmode mode, string acronyms)
    {
        Assert.True(acronyms.TryParseMods(mode, out Mod[] mods), $"{acronyms} parses");
        return mods;
    }

    /// <summary>The osu! API's description of a test beatmap, with the difficulty values of its file.</summary>
    private static BeatmapExtended FromFile(int beatmapId)
    {
        string[] lines = File.ReadAllLines(FileBeatmaps.PathOf(beatmapId));
        float Value(string key) => float.Parse(lines.First(line => line.StartsWith(key + ":"))[(key.Length + 1)..].Trim(),
            CultureInfo.InvariantCulture);
        int hitObjects = Array.IndexOf(lines, "[HitObjects]");
        int[] types = lines.Skip(hitObjects + 1).Where(line => line.Contains(','))
            .Select(line => int.Parse(line.Split(',')[3], CultureInfo.InvariantCulture)).ToArray();

        return new BeatmapExtended
        {
            Id = beatmapId,
            ModeInt = (int)Value("Mode"),
            CS = Value("CircleSize"),
            AR = lines.Any(line => line.StartsWith("ApproachRate:")) ? Value("ApproachRate") : Value("OverallDifficulty"),
            Accuracy = Value("OverallDifficulty"),
            Drain = Value("HPDrainRate"),
            CountCircles = types.Count(type => (type & 1) != 0),
            CountSliders = types.Count(type => (type & (2 | 128)) != 0),
            CountSpinners = types.Count(type => (type & 8) != 0)
        };
    }

    private sealed class FileBeatmaps : IBeatmapFileSource
    {
        public Task<Stream> OpenAsync(int beatmapId, string? checksum, CancellationToken cancellationToken) =>
            Task.FromResult<Stream>(File.OpenRead(PathOf(beatmapId)));

        public static string PathOf(int beatmapId) =>
            Path.Combine(AppContext.BaseDirectory, "testdata", "beatmaps", $"{beatmapId}.osu");
    }
}
