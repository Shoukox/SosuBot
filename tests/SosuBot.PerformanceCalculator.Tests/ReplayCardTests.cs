using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using SosuBot.Services;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>The card a replay file is answered with.</summary>
public sealed class ReplayCardTests
{
    public static ReplayCardData Sample(OsuGameMode mode = OsuGameMode.Osu, byte[]? background = null) => new()
    {
        Title = "Leave The Lights On (KROT Remix) (Cut Ver.)",
        Artist = "Meiko",
        DifficultyName = "Flowziee's Insane",
        Mapper = "JayBone",
        Status = "ranked",
        Mode = mode,
        Background = background,
        LengthSeconds = 103,
        MaxCombo = 512,
        Bpm = 170,
        CircleSize = mode == OsuGameMode.Mania ? 7 : 4,
        ApproachRate = 8.7,
        Drain = 5,
        OverallDifficulty = 8,
        StarRating = 4.41,
        Mods = TestMods.Badges("HD", "DT"),
        Score = 662_293,
        MaxScore = 1_000_000,
        AccuracyPercent = 93.15,
        Combo = 362,
        Pp = 54.93,
        FullComboPp = 86.53,
        PerfectPp = 143.72,
        Hits = [("300", 312), ("100", 31), ("50", 2), ("Miss", 7)]
    };

    [Theory]
    [InlineData(OsuGameMode.Osu)]
    [InlineData(OsuGameMode.Taiko)]
    [InlineData(OsuGameMode.Catch)]
    [InlineData(OsuGameMode.Mania)]
    public void TheCardIsAPngOfTheCardSize(OsuGameMode mode)
    {
        using MemoryStream png = new ReplayCardGenerator().Generate(Sample(mode));
        using Image<Rgba32> image = Image.Load<Rgba32>(png);

        Assert.Equal(ReplayCardGenerator.Width, image.Width);
        Assert.Equal(ReplayCardGenerator.Height, image.Height);
    }

    [Fact]
    public void LongTextsBrokenCoversAndMissingPpDoNotBreakTheCard()
    {
        ReplayCardData data = Sample(background: "not an image"u8.ToArray());
        data = new ReplayCardData
        {
            Title = string.Concat(Enumerable.Repeat("Very Long Title ", 20)),
            Artist = string.Concat(Enumerable.Repeat("Артист ", 30)),
            DifficultyName = string.Concat(Enumerable.Repeat("Extra ", 20)),
            Mapper = "someone with a long name",
            Status = "graveyard",
            Background = data.Background,
            Mods = TestMods.Badges("HD", "HR", "DT:1.3", "FL", "SD", "NF", "EZ", "HT", "SO", "TD"),
            StarRating = 12.5,
            Hits = data.Hits
        };

        using MemoryStream png = new ReplayCardGenerator().Generate(data);

        Assert.True(png.Length > 0);
    }

    [Theory]
    [InlineData("replay.osr", true)]
    [InlineData("Guest playing Song.OSR", true)]
    [InlineData("skin.osk", false)]
    [InlineData(null, false)]
    public void OnlyOsrFilesAreReplays(string? fileName, bool expected) =>
        Assert.Equal(expected, ReplayCardService.IsReplayFile(
            fileName is null ? null : new Telegram.Bot.Types.Document { FileName = fileName, FileId = "x", FileUniqueId = "x" }));

    [Theory]
    [InlineData(97.2756, "97.27%")]
    [InlineData(99.999, "99.99%")]
    [InlineData(97.27, "97.27%")]
    [InlineData(100, "100.00%")]
    [InlineData(0, "0.00%")]
    public void AccuracyIsCutOffLikeInLast(double percent, string shown) =>
        Assert.Equal(shown, $"{ScoreFormat.Accuracy(percent)}%");

    [Theory]
    [InlineData("XH", "SS")]
    [InlineData("X", "SS")]
    [InlineData("SH", "S")]
    [InlineData("A", "A")]
    [InlineData("F", "F")]
    [InlineData(null, "F")]
    public void GradesAreShownAsPlayersKnowThem(string? rank, string shown) =>
        Assert.Equal(shown, ScoreFormat.Grade(rank));

    [Fact]
    public void TheCardShowsTheGrade()
    {
        string Picture(string rank)
        {
            ReplayCardData sample = Sample();
            using MemoryStream png = new ReplayCardGenerator().Generate(new ReplayCardData
            {
                Title = sample.Title, Artist = sample.Artist, DifficultyName = sample.DifficultyName,
                Mapper = sample.Mapper, Status = sample.Status, Rank = rank
            });
            return Convert.ToHexString(png.ToArray());
        }

        Assert.NotEqual(Picture("S"), Picture("F"));
    }
}
