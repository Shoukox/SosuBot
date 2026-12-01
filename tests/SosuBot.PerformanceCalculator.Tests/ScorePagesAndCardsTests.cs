using System.Text;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization.Languages;
using SosuBot.Services;
using Telegram.Bot.Types.ReplyMarkups;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>The pages of /score and the cards of /last and of beatmap, score and profile links.</summary>
public sealed class ScorePagesAndCardsTests
{
    private static Score ScoreWith(long id, long totalScore, params string[] mods) => new()
    {
        Id = id,
        TotalScore = (int)totalScore,
        Rank = "A",
        Mods = mods.Select(acronym => new Mod { Acronym = acronym }).ToArray(),
        Statistics = new ScoreStatistics { Great = 100 },
        Accuracy = 0.95f,
        MaxCombo = 100,
        EndedAt = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc)
    };

    private static readonly BeatmapExtended Beatmap = new()
    {
        Id = 1500550, Version = "Insane", Status = "ranked", MaxCombo = 300, Url = "https://osu.ppy.sh/b/1500550"
    };

    private static readonly BeatmapsetExtended Beatmapset = new() { Id = 572809, Title = "Song" };

    [Fact]
    public void OnlyTheBestScoreOfEachModsCounts()
    {
        Score[] best = ScorePages.BestPerMods([ScoreWith(1, 100, "HD"), ScoreWith(2, 300, "HD"), ScoreWith(3, 200)]);

        Assert.Equal([2L, 3L], best.Select(score => score.Id!.Value));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(11, 3)]
    public void ScoresComeInPagesOfFive(int scores, int pages) => Assert.Equal(pages, ScorePages.PageCount(scores));

    [Fact]
    public void APageShowsItsFiveScoresAndButtonsThatWrapAround()
    {
        Score[] scores = Enumerable.Range(1, 12).Select(i => ScoreWith(i, 1000 - i, $"M{i}")).ToArray();

        string text = ScorePages.Text(new English(), 7, "Some Player", scores, Beatmap, Beatmapset,
            Playmode.Osu, page: 2);
        InlineKeyboardButton[] buttons = ScorePages.Keyboard(0, scores.Length, 1500550, 7, Playmode.Mania, "Some Player")!
            .InlineKeyboard.Single().ToArray();

        Assert.Equal(2, CountOf("/scores/", text));
        Assert.Contains("/scores/11\"", text);
        Assert.Contains("/scores/12\"", text);
        Assert.Equal(["◀️", "1/3", "▶️"], buttons.Select(button => button.Text));
        Assert.Equal("score 2 1500550 7 3 Some Player", buttons[0].CallbackData);
        Assert.Equal("score 1 1500550 7 3 Some Player", buttons[2].CallbackData);
        Assert.Null(ScorePages.Keyboard(0, 5, 1500550, 7, Playmode.Osu, "x"));
    }

    [Fact]
    public void APageButtonIsReadBackAndFitsTelegram()
    {
        string data = ScorePages.Keyboard(1, 30, 4983215, 15319810, Playmode.Catch, "A Long Name 123")!
            .InlineKeyboard.Single().ElementAt(2).CallbackData!;

        Assert.True(Encoding.UTF8.GetByteCount(data) <= 64);
        Assert.Equal(new ScorePages.PageRequest(2, 4983215, 15319810, Playmode.Catch, "A Long Name 123"),
            ScorePages.Parse(data));
        Assert.Null(ScorePages.Parse("score x 1 2 3 name"));
        Assert.Null(ScorePages.Parse("score 1 1 2 9 name"));
        Assert.Null(ScorePages.Parse("userp 1 1 2 0 name"));
    }

    [Fact]
    public void AScoreCardCaptionNamesThePlayerTheBeatmapAndWhen()
    {
        string caption = ScoreCardService.Caption(7, "a<b", ScoreWith(42, 1), Beatmap, Beatmapset,
            new ScoreHelper(null!), when: "5 minutes ago");

        Assert.Contains("<b>a&lt;b</b>", caption);
        Assert.Contains("<a href=\"https://osu.ppy.sh/b/1500550\">Song [Insane]</a>", caption);
        Assert.Contains("📅 5 minutes ago · ", caption);
        Assert.Contains("/scores/42", caption);
    }

    [Fact]
    public void TheBeatmapCardShowsSsAnd99And98InEachScoringSystemButOnlySsInMania()
    {
        PlayEvaluation evaluated = new() { Outcome = PlayEvaluationOutcome.Evaluated, Pp = 100, Accuracy = 0.9901, SsPp = 120 };

        IReadOnlyList<PpPresetRow> rows = BeatmapCardService.Presets(evaluated, evaluated, evaluated, evaluated);
        IReadOnlyList<PpPresetRow> mania = BeatmapCardService.Presets(evaluated, null, evaluated, null);

        Assert.Equal(["osu!stable", "osu!lazer"], rows.Select(row => row.Title));
        Assert.Equal([100, 99.01, 99.01], rows[0].Plays.Select(play => Math.Round(play.AccuracyPercent, 2)));
        Assert.Equal([120.0, 100, 100], rows[1].Plays.Select(play => play.Pp!.Value));
        Assert.All(mania, row => Assert.Equal(120, Assert.Single(row.Plays).Pp));
    }

    [Theory]
    [InlineData(OsuGameMode.Osu, 3)]
    [InlineData(OsuGameMode.Mania, 1)]
    public void TheBeatmapCardIsAPngOfItsSize(OsuGameMode mode, int plays)
    {
        PpPreset[] presets = Enumerable.Range(0, plays).Select(i => new PpPreset(100 - i, i == 2 ? null : 200 - i)).ToArray();
        using MemoryStream png = new BeatmapCardGenerator().Generate(new BeatmapCardData
        {
            Title = "Song", Artist = "Artist", DifficultyName = "Insane", Mapper = "Mapper", Status = "ranked",
            Mode = mode, Background = "broken"u8.ToArray(), StarRating = 5.5, Mods = ["HD"],
            Presets = [new PpPresetRow("osu!stable", presets), new PpPresetRow("osu!lazer", presets)]
        });
        using Image<Rgba32> image = Image.Load<Rgba32>(png);

        Assert.Equal(BeatmapCardGenerator.Width, image.Width);
        Assert.Equal(BeatmapCardGenerator.HeightFor(2), image.Height);
    }

    [Fact]
    public void ALastAnswerSendsAtMostFiveCards() => Assert.Equal(5, SosuBot.TelegramHandlers.Commands.OsuLastCommand.MaxScoreCards);

    private static int CountOf(string part, string text) =>
        (text.Length - text.Replace(part, "").Length) / part.Length;
}
