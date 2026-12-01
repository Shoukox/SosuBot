using System.Globalization;
using SosuBot.Graphics;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

public class ScoreFormatTests
{
    [Theory]
    [InlineData(0.9137, "91.37")]
    [InlineData(0.972756, "97.27")]
    [InlineData(0.99999, "99.99")]
    [InlineData(1.0, "100.00")]
    public void AccuracyIsCutOffAndNotSpoiltByFloatingPoint(double fraction, string shown)
    {
        Assert.Equal(shown, ScoreFormat.AccuracyOfFraction(fraction));
    }

    [Theory]
    [InlineData(0.9137f, "91.37")]
    [InlineData(0.9999f, "99.99")]
    [InlineData(0.98f, "98.00")]
    public void TheApisFloatAccuracyIsShownAsOsuShowsIt(float fraction, string shown)
    {
        Assert.Equal(shown, ScoreFormat.AccuracyOfFraction(fraction));
    }

    [Fact]
    public void TheHostsLanguageDoesNotChangeTheNumbers()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            Assert.Equal("91.37", ScoreFormat.AccuracyOfFraction(0.9137));
            Assert.Equal("6.48", ScoreFormat.Stars(6.4789));
            Assert.Equal("727.30", ScoreFormat.Pp(727.3));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData(double.NaN, "—")]
    public void MissingNumbersShowADash(double? value, string shown)
    {
        Assert.Equal(shown, ScoreFormat.Pp(value));
        Assert.Equal(shown, ScoreFormat.Stars(value));
        Assert.Equal(shown, ScoreFormat.Accuracy(value));
    }

    [Theory]
    [InlineData("XH", true, "SS")]
    [InlineData("X", true, "SS")]
    [InlineData("SH", true, "S")]
    [InlineData("A", true, "A")]
    [InlineData("A", false, "F")]
    [InlineData(null, null, "F")]
    public void AFailedPlayIsAnFAndSilverIsStillSS(string? rank, bool? passed, string grade)
    {
        Assert.Equal(grade, ScoreFormat.Grade(ScoreFormat.RankOf(rank, passed)));
    }

    [Fact]
    public void SilverGradesAreTheHiddenOnes()
    {
        Assert.True(ScoreFormat.IsSilver("XH"));
        Assert.True(ScoreFormat.IsSilver("sh"));
        Assert.False(ScoreFormat.IsSilver("X"));
    }
}
