using OsuApi.BanchoV2.Models;
using SosuBot.Database.Models;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization.Languages;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

public class ScoreTextTests
{
    private static Score Score(bool passed = true, string rank = "XH") => new()
    {
        Id = 42,
        BeatmapId = 7,
        Passed = passed,
        Rank = rank,
        Accuracy = 0.9137f,
        MaxCombo = 300,
        Pp = 123.456f,
        Mods = [new Mod { Acronym = "HD" }, new Mod { Acronym = "CL" }],
        Statistics = new ScoreStatistics { Great = 900, LargeTickHit = 120, SmallTickHit = 30, Miss = 2 }
    };

    [Fact]
    public void AScoreIsShownWithTheSharedRules()
    {
        string text = ScoreText.Of(new English(), Score(), Playmode.Catch);

        Assert.Contains("⚪️SS", text);
        Assert.Contains("900/120/30/2", text);
        Assert.Contains("91.37", text);
        Assert.Contains("+HD", text);
        Assert.DoesNotContain("CL", text);
        Assert.Contains("123.46", text);
        Assert.Contains("https://osu.ppy.sh/beatmaps/7", text);
        Assert.Contains("https://osu.ppy.sh/scores/42", text);
    }

    [Fact]
    public void AFailedScoreIsAnF()
    {
        Assert.Equal("🟣F", ScoreText.Grade(Score(passed: false, rank: "A")));
    }

    [Fact]
    public void UserBestNumbersScoresAcrossPagesAndEncodesTheName()
    {
        string text = UserBestPages.Text(new English(), 1, "<b>evil</b>", Playmode.Osu, [Score(), Score()], page: 1);

        Assert.Contains("&lt;b&gt;evil&lt;/b&gt;", text);
        Assert.Contains("6. ", text);
        Assert.Contains("7. ", text);
    }

    [Theory]
    [InlineData("userbest 2 3 99 some player", 2)]
    [InlineData("userbest next 0 3 99 some player", 1)]
    [InlineData("userbest previous 2 3 99 some player", 1)]
    public void UserBestButtonsOldAndNewAreUnderstood(string data, int page)
    {
        UserBestPages.PageRequest? request = UserBestPages.Parse(data);

        Assert.NotNull(request);
        Assert.Equal(page, request.Page);
        Assert.Equal(Playmode.Mania, request.Mode);
        Assert.Equal(99, request.PlayerId);
        Assert.Equal("some player", request.PlayerName);
    }

    [Theory]
    [InlineData("userbest previous 0 3 99 x")]
    [InlineData("userbest 1 9 99 x")]
    [InlineData("score 1 3 99 x")]
    public void OtherDataIsNotAUserBestPage(string data)
    {
        Assert.Null(UserBestPages.Parse(data));
    }
}
