using osu.Game.Rulesets.Scoring;
using OsuApi.BanchoV2.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

public class HitsTests
{
    private static readonly ScoreStatistics CatchStatistics = new()
    {
        Great = 900, LargeTickHit = 120, SmallTickHit = 300, SmallTickMiss = 4, Miss = 2, LargeTickMiss = 1
    };

    [Fact]
    public void CatchDropletsAreThe100sAndTinyDropletsThe50s()
    {
        LegacyHits hits = Hits.Legacy(CatchStatistics.ToStatistics(), Playmode.Catch);

        Assert.Equal(new LegacyHits(900, 120, 300, 0, 4, 3), hits);
        Assert.Equal("900/120/300", Hits.Text(hits, Playmode.Catch));
    }

    [Fact]
    public void AFailedCatchScoreKeepsItsDropletsForThePpEstimate()
    {
        var score = new Score { Passed = false, RulesetId = 2, Mods = [], Statistics = CatchStatistics };

        Play play = Play.FromScore(score, Playmode.Catch);

        Assert.Equal(120, play.Statistics![HitResult.LargeTickHit]);
        Assert.Equal(300, play.Statistics[HitResult.SmallTickHit]);
        Assert.Equal(4, play.Statistics[HitResult.SmallTickMiss]);
        Assert.False(play.Statistics.ContainsKey(HitResult.Good));
    }

    [Theory]
    [InlineData(Playmode.Osu, "300/100/50")]
    [InlineData(Playmode.Taiko, "300/100")]
    [InlineData(Playmode.Catch, "300/100/50")]
    [InlineData(Playmode.Mania, "320/300/200/100/50")]
    public void TextShowsTheCountsOfTheMode(Playmode mode, string expected)
    {
        var labelled = new LegacyHits(300, 100, 50, 320, 200, 0);

        Assert.Equal(expected, Hits.Text(labelled, mode));
    }

    [Theory]
    [InlineData(Playmode.Osu)]
    [InlineData(Playmode.Taiko)]
    [InlineData(Playmode.Catch)]
    [InlineData(Playmode.Mania)]
    public void LegacyCountsSurviveTheRoundTripThroughOsusHitResults(Playmode mode)
    {
        LegacyHits counts = mode switch
        {
            Playmode.Taiko => new LegacyHits(500, 40, 0, 0, 0, 3),
            Playmode.Osu => new LegacyHits(500, 40, 5, 0, 0, 3),
            // Catch has no geki among osu!'s hit results; its katu are the missed tiny droplets.
            Playmode.Catch => new LegacyHits(500, 40, 5, 0, 9, 3),
            _ => new LegacyHits(500, 40, 5, 70, 9, 3)
        };

        Assert.Equal(counts, Hits.Legacy(Hits.FromLegacy(counts, mode), mode));
    }
}
