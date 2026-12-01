using SosuBot.Database.Models;
using SosuBot.Helpers;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>How the text after a command splits into the player and the mode.</summary>
public sealed class OsuCommandArgumentsTests
{
    [Theory]
    [InlineData("/user", null, null)]
    [InlineData("/user mrekk", "mrekk", null)]
    [InlineData("/user - HateP -", "- HateP -", null)]
    [InlineData("/user mrekk mode=taiko", "mrekk", Playmode.Taiko)]
    [InlineData("/user t mrekk", "mrekk", Playmode.Taiko)]
    [InlineData("/user mrekk mania", "mrekk", Playmode.Mania)]
    [InlineData("/user O", null, Playmode.Osu)]
    [InlineData("/user   mrekk   c", "mrekk", Playmode.Catch)]
    public void TheModeIsTakenOutAndTheRestIsThePlayer(string text, string? username, Playmode? mode)
    {
        OsuCommandArguments.Player? player = OsuCommandArguments.ParsePlayer(text);

        Assert.NotNull(player);
        Assert.Equal(username, player.Username);
        Assert.Equal(mode, player.Playmode);
    }

    [Theory]
    [InlineData("/user mrekk taiko mania")] // two modes
    [InlineData("/user mrekk mode=taiko m")] // a mode twice
    [InlineData("/user mrekk mode=drums")] // an unknown mode
    [InlineData("/user mrekk a=b")] // an unknown keyword
    public void MalformedArgumentsAreRejected(string text)
    {
        Assert.Null(OsuCommandArguments.Parse(text));
    }

    [Fact]
    public void AlreadySplitArgumentsParseTheSameWay()
    {
        OsuCommandArguments.Parsed? parsed = OsuCommandArguments.Parse(["", "Blue Archive", "mode=catch", " "]);

        Assert.NotNull(parsed);
        Assert.Equal(["Blue Archive"], parsed.Parameters);
        Assert.Equal(Playmode.Catch, parsed.Playmode);
    }

    [Theory]
    [InlineData("/compare mrekk whitecat", "mrekk", "whitecat")]
    [InlineData("/compare - HateP - | whitecat", "- HateP -", "whitecat")]
    [InlineData("/compare mrekk whitecat osu", "mrekk", "whitecat")]
    public void TwoPlayersSplitOnASeparatorOrInTwo(string text, string first, string second)
    {
        OsuCommandArguments.Parsed parsed = OsuCommandArguments.Parse(text)!;

        Assert.True(OsuCommandArguments.TrySplitPlayers(parsed, out string? firstUsername, out string? secondUsername));
        Assert.Equal(first, firstUsername);
        Assert.Equal(second, secondUsername);
    }

    [Theory]
    [InlineData("/compare a b d")] // "c" alone would be the catch mode
    [InlineData("/compare a | b | c")]
    [InlineData("/compare a |")]
    public void AnythingElseIsNotTwoPlayers(string text)
    {
        OsuCommandArguments.Parsed parsed = OsuCommandArguments.Parse(text)!;

        Assert.False(OsuCommandArguments.TrySplitPlayers(parsed, out _, out _));
    }
}
