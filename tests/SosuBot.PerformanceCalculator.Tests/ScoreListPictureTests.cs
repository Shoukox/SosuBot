using System.Text.Json;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Localization.Languages;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using SosuBot.TelegramHandlers.Callbacks;
using SosuBot.TelegramHandlers.Commands;
using Telegram.Bot.Types;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>The pictures of /userbest, /lastbest and /last with several scores.</summary>
public sealed class ScoreListPictureTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

    private static Score Score(params Mod[] mods) => new()
    {
        Id = 42,
        Passed = true,
        Rank = "S",
        Accuracy = 0.9826f,
        Pp = 534.5f,
        Weight = new Weight { Percentage = 95, Pp = 507.775 },
        EndedAt = Now.AddMonths(-15),
        Mods = mods,
        Beatmap = new BeatmapExtended { Version = "Chaos Elixir" },
        Beatmapset = new Beatmapset { Title = "Poison (Nightcore & Cut Ver.)", Artist = "Groove Coverage" }
    };

    private static Mod Mod(string acronym, string? settings = null) => new()
    {
        Acronym = acronym,
        Settings = settings is null ? null : JsonSerializer.Deserialize<Settings>(settings)
    };

    [Fact]
    public void ARowSaysWhatTheWebsiteSays()
    {
        ScoreListCardData card = ScoreListCardService.BestPageData(new Deutsch(), [(Score(Mod("NC"), Mod("CL")), 1)],
            Playmode.Osu, 200, Now);
        ScoreListRow row = Assert.Single(card.Rows);

        Assert.Equal(("Beste Performance", 200), (card.Title, card.Count));
        Assert.Equal(1, row.Number);
        Assert.Equal("S", row.Rank);
        Assert.Equal("Poison (Nightcore & Cut Ver.)", row.Title);
        Assert.Equal("von Groove Coverage", row.Artist);
        Assert.Equal("Chaos Elixir", row.Difficulty);
        Assert.Equal("vor 15 Monaten", row.When);
        Assert.Equal(("508pp", "95% gewichtet"), (row.Side, row.Detail));
        Assert.Equal("98.26", ScoreFormat.Accuracy(row.AccuracyPercent));
        Assert.Equal("535", ScoreFormat.WholePp(row.Pp));
        Assert.Equal("NC", Assert.Single(row.Mods).Acronym);
    }

    [Theory]
    [InlineData(90 * 60, "90 minutes ago")]
    [InlineData(36 * 3600, "36 hours ago")]
    [InlineData(45 * 86400, "45 days ago")]
    [InlineData(365 * 86400, "12 months ago")]
    [InlineData(700 * 86400, "23 months ago")]
    [InlineData(1096 * 86400, "3 years ago")]
    public void TimeIsInTheUnitsOfTheWebsite(int seconds, string expected) =>
        Assert.Equal(expected, LocalizationMessageHelper.WebsiteTimeAgo(new English(), Now.AddSeconds(-seconds), Now));

    [Theory]
    [InlineData(Playmode.Osu, "HD", "HR", "DT", "NC", "HT", "EZ", "NF", "FL", "SD", "PF", "SO", "TD", "DA", "MR")]
    [InlineData(Playmode.Taiko, "HD", "HR", "DT", "FL", "SD", "EZ")]
    [InlineData(Playmode.Catch, "HD", "HR", "DT", "FL", "EZ")]
    [InlineData(Playmode.Mania, "HD", "FI", "DT", "NC", "MR", "4K", "7K", "DS")]
    public void ModsHaveTheIconsOfOsu(Playmode mode, params string[] acronyms)
    {
        ModBadge[] badges = ModBadges.Of(acronyms.Select(acronym => Mod(acronym)), mode);

        Assert.Equal(acronyms, badges.Select(badge => badge.Acronym));
        Assert.All(badges, badge => Assert.NotNull(badge.Icon));
    }

    [Fact]
    public void ACustomSpeedStandsNextToItsModAndAnUnknownModKeepsItsName()
    {
        ModBadge[] badges = ModBadges.Of([Mod("DT", """{"speed_change":1.2}"""), Mod("HD"), Mod("ZZ")], Playmode.Osu);

        Assert.Equal(["1.20x", "", ""], badges.Select(badge => badge.Extra));
        Assert.Equal("ZZ", badges[2].Acronym);
        Assert.Null(badges[2].Icon);
        Assert.NotEqual(badges[0].Color, badges[2].Color);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(OsuLastPictureCommand.MaxListedScores)]
    public void AListIsAsHighAsTheCardOfOneScoreWithAnyNumberOfScores(int scores)
    {
        ScoreListCardData card = ScoreListCardService.BestPageData(new Russian(),
            Enumerable.Range(1, scores).Select(number =>
                (Score(Mod("HD"), Mod("DT", """{"speed_change":1.2}"""), Mod("ZZ")), number + 195)),
            Playmode.Osu, null, Now);
        using MemoryStream png = new ScoreListCardGenerator().Generate(card);
        using Image<Rgba32> image = Image.Load<Rgba32>(png);

        Assert.Equal((ScoreListCardGenerator.Width, ScoreCardGenerator.Height), (image.Width, image.Height));
    }

    [Fact]
    public void ABestScoreShowsItsCoverStarsAndStatus()
    {
        Score score = Score(Mod("DT"));
        score.Beatmap!.Status = "loved";
        byte[] cover = [1, 2, 3];

        ScoreListRow row = Assert.Single(ScoreListCardService.BestPageData(new English(), [(score, 1)], Playmode.Osu,
            null, Now, [new RowArt(cover, 8.12)]).Rows);

        Assert.Equal((cover, 8.12, "loved"), (row.Background, row.StarRating, row.Status));
    }

    [Fact]
    public void TheCaptionLinksEachScoreByItsNumber()
    {
        string caption = ScoreListCardService.Caption(7, "a<b", Playmode.Mania,
            new[] { Score(), Score() }.Select(UserBestPages.Numbered(1)));

        Assert.Contains("a&lt;b", caption);
        Assert.Contains("/scores/42\">score6</a> | ", caption);
        Assert.Contains("/scores/42\">score7</a>", caption);
    }

    [Fact]
    public void ALatestBestScoreSaysItsPlace()
    {
        ScoreListCardData card = ScoreListCardService.LatestBestData(new English(), [(Score(), 17)], Playmode.Osu, Now);

        Assert.Equal("Latest Best Performance", card.Title);
        ScoreListRow row = Assert.Single(card.Rows);
        Assert.Equal((17, "15 months ago"), (row.Number, row.When));
    }

    [Fact]
    public void ARecentPlayShowsItsComboHitsAndPp()
    {
        Score score = Score(Mod("HD"));
        score.Passed = false;
        score.MaxCombo = 412;
        score.Statistics = new ScoreStatistics { Great = 900, Ok = 20, Meh = 1, Miss = 3 };
        var evaluation = new PlayEvaluation
            { Outcome = PlayEvaluationOutcome.Evaluated, Pp = 210.4, IfFcPp = 305.6, MaxCombo = 1262 };

        ScoreListRow row = ScoreListCardService.RecentRow(new English(),
            new RecentPlay(score, new BeatmapExtended { Version = "Insane" }, Playmode.Osu, score.Beatmapset), 3,
            evaluation, null, Now);

        Assert.Equal((3, "F"), (row.Number, row.Rank));
        Assert.Equal(("412x/1262x", "900/20/1/3"), (row.Side, row.Detail));
        Assert.Equal((210.4, 305.6), (row.Pp, row.FullComboPp));
    }

    [Fact]
    public void ARowStandsOverItsCoverAndWithoutAReadableOneIsPlain()
    {
        using Image<Rgba32> cover = new(1800, 500, SixLabors.ImageSharp.Color.White.ToPixel<Rgba32>());
        using var bytes = new MemoryStream();
        cover.SaveAsJpeg(bytes);

        using Image<Rgba32> withCover = Draw(bytes.ToArray());
        using Image<Rgba32> broken = Draw("broken"u8.ToArray());
        using Image<Rgba32> plain = Draw(null);

        // An empty spot of the row: the white cover shows through, darkened.
        Assert.InRange(withCover[1050, 690].R, (byte)60, (byte)120);
        Assert.Equal(plain[1050, 690], broken[1050, 690]);
        Assert.NotEqual(plain[1050, 690], withCover[1050, 690]);
        // The corner of the row stays cut.
        Assert.Equal(plain[37, 475], withCover[37, 475]);

        static Image<Rgba32> Draw(byte[]? background)
        {
            using MemoryStream png = new ScoreListCardGenerator().Generate(new ScoreListCardData
                { Title = "Recent Plays", Rows = [new ScoreListRow { Rank = "A", Background = background }] });
            return Image.Load<Rgba32>(png);
        }
    }

    /// <summary>ActivatorUtilities fills even optional parameters, and a text command would start to draw.</summary>
    [Theory]
    [InlineData(typeof(OsuLastCommand))]
    [InlineData(typeof(OsuLastBestCommand))]
    [InlineData(typeof(OsuUserbestCommand))]
    public void TextCommandsTakeNoDrawingServices(Type command) =>
        Assert.DoesNotContain(command.GetConstructors().Single().GetParameters(), parameter =>
            parameter.ParameterType == typeof(ScoreCardService) || parameter.ParameterType == typeof(ScoreListCardService));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyPagesOfAPictureAreLimited(bool picture)
    {
        var message = new Message { Id = 1, Chat = new Chat { Id = 1 }, Photo = picture ? [new PhotoSize()] : null };
        var button = new CallbackQuery { Id = "1", From = new Telegram.Bot.Types.User { Id = 1 }, Message = message };
        var callback = new OsuUserBestCallback(null!, null!, null!);
        callback.SetContext(new CommandContext<CallbackQuery>(new FakeBotClient(), button, new RecordingCommandReply(),
            () => (ILocalization)new English(), CancellationToken.None));

        Assert.Equal(picture ? RateLimiterFactory.RateLimitPolicy.Command : null, callback.RateLimit);
    }
}
