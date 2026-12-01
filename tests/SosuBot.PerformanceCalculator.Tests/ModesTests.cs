using Xunit;
using SosuBot.Database.Models;

namespace SosuBot.PerformanceCalculator.Tests;

public class ModesTests
{
    [Theory]
    [InlineData("osu", Playmode.Osu)]
    [InlineData("std", Playmode.Osu)]
    [InlineData("o", Playmode.Osu)]
    [InlineData("Taiko", Playmode.Taiko)]
    [InlineData("t", Playmode.Taiko)]
    [InlineData("ctb", Playmode.Catch)]
    [InlineData("fruits", Playmode.Catch)]
    [InlineData("catch", Playmode.Catch)]
    [InlineData(" mode=m ", Playmode.Mania)]
    [InlineData("mode=mania", Playmode.Mania)]
    public void EveryWayOfWritingAModeIsUnderstood(string text, Playmode expected)
    {
        Assert.Equal(expected, Modes.Parse(text));
    }

    [Theory]
    [InlineData("2")]
    [InlineData("cookiezi")]
    [InlineData("")]
    [InlineData(null)]
    public void NumbersAndNicknamesAreNotModes(string? text)
    {
        Assert.Null(Modes.Parse(text));
    }

    [Theory]
    [InlineData(0, Playmode.Osu)]
    [InlineData(3, Playmode.Mania)]
    public void RulesetIdsMapToModes(int id, Playmode expected)
    {
        Assert.Equal(expected, Modes.FromId(id));
        Assert.Equal(expected, Modes.FromId(id.ToString()));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void UnknownRulesetIdsAreRejected(int id)
    {
        Assert.Null(Modes.FromId(id));
        Assert.Null(Modes.FromId("x"));
    }

    [Fact]
    public void OsuNamesTheCatchRulesetFruits()
    {
        Assert.Equal("fruits", Playmode.Catch.ToRuleset());
        Assert.Equal(Playmode.Catch, Modes.FromOsu("fruits"));
        Assert.Equal(Playmode.Catch, Modes.FromOsu(null, 2));
        Assert.Equal("osu!catch", Playmode.Catch.ToGamemode());
    }
}
