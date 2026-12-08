using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>
/// Draws a sample of every picture the bot sends into the folder in <c>SCORECARD_SAMPLES</c>, to look at the pictures
/// without running the bot. A <c>bg.png</c> or <c>bg.jpg</c> in that folder becomes the backgrounds, avatars and
/// banners. Without the variable the test does nothing.
/// </summary>
/// <remarks>
/// SCORECARD_SAMPLES=/tmp/test dotnet test tests/SosuBot.PerformanceCalculator.Tests -c Release --filter CardPreviews
/// </remarks>
public sealed class CardPreviews
{
    [Fact]
    public void Render()
    {
        string? dir = Environment.GetEnvironmentVariable("SCORECARD_SAMPLES");
        if (string.IsNullOrWhiteSpace(dir)) return;
        Directory.CreateDirectory(dir);

        string? bgPath = new[] { "bg.png", "bg.jpg" }.Select(name => Path.Combine(dir, name)).FirstOrDefault(File.Exists);
        byte[]? art = bgPath is null ? null : File.ReadAllBytes(bgPath);

        void Save(string name, Func<MemoryStream> generate)
        {
            using MemoryStream picture = generate();
            // The generators write JPEG or PNG; the extension only has to let a viewer open the file.
            string extension = picture.Length > 2 && picture.GetBuffer()[0] == 0xFF ? "jpg" : "png";
            File.WriteAllBytes(Path.Combine(dir, $"{name}.{extension}"), picture.ToArray());
        }

        // /scorep, /score and /last in picture chats, links to scores.
        var scores = new ScoreCardGenerator();
        Save("scorep-passed", () => scores.Generate(Score(art, "SH", 534.33, null, "Nhelv")));
        Save("scorep-failed", () => scores.Generate(Score(art, "F", 112.4, 63.37, "Nhelv")));
        Save("scorep-long-title", () => scores.Generate(Score(art, "A", 1204.57, null,
            "Очень длинное название карты, которое не помещается в одну строку целиком")));
        Save("scorep-mania", () => scores.Generate(Score(art, "S", 412.2, null, "Nhelv", OsuGameMode.Mania,
            [("320", 1820), ("300", 640), ("200", 31), ("100", 9), ("50", 2), ("Miss", 4)])));

        // /userp, /user in picture chats, links to profiles.
        Save("userp", () => new UserProfileCardGenerator().Generate(new UserProfileCardData
        {
            Username = "Shoukko", CountryCode = "UZ", Mode = OsuGameMode.Osu, Avatar = art, Banner = art,
            GlobalRank = 12_345, CountryRank = 12, Pp = 7421.5, AccuracyPercent = 98.31, PlayCount = 45_210,
            PlayTimeHours = 1630, MaximumCombo = 3210, Level = 101, LevelProgress = 42, PpDifference = "(+12.30)",
            AccuracyDifference = "(+0.01%)", PlayTimeDifference = "(+2h)", SilverSs = 3, Ss = 41, SilverS = 120,
            S = 890, A = 1540, Registered = "12.03.2016", Achievements = "182/312"
        }));

        // /osucard.
        Save("osucard", () => new ProfileCardGenerator().Generate(new ProfileCardData
        {
            Username = "Shoukko", PlayerId = 2, Mode = OsuGameMode.Osu, Avatar = art,
            Skills = new PlayerSkills(Aim: 3.1, Speed: 2.6, Accuracy: 2.2, Stars: 6.8, CalculatedScores: 100)
        }));

        // /userbest, /lb and /last N.
        var list = new ScoreListCardGenerator();
        ScoreListRow[] rows = Enumerable.Range(1, 5).Select(i => new ScoreListRow
        {
            Number = i, Rank = i == 3 ? "F" : i % 2 == 0 ? "A" : "SH", Title = i == 2
                ? "Очень длинное название карты, которое не помещается в одну строку целиком"
                : "Nhelv",
            Artist = "Silentroom", Difficulty = "iniquitatem", When = $"{i} days ago",
            Mods = i == 2 ? TestMods.Badges("HD", "DT:1.2") : TestMods.Badges("HD", "DT"), AccuracyPercent = 99.1 - i,
            Side = "1204x", Detail = "2032/98/1/0", Pp = 600 - i * 37.5, FullComboPp = 640 - i * 30, Background = art,
            StarRating = new[] { 7.03, 10.24, 4.5, 6.66, 2.1 }[i - 1],
            Status = new[] { "ranked", "graveyard", "loved", "qualified", "pending" }[i - 1]
        }).ToArray();
        Save("userbest", () => list.Generate(new ScoreListCardData { Title = "Best performance", Count = 5, Rows = rows }));
        Save("last-list", () => list.Generate(new ScoreListCardData { Title = "Recent scores", Rows = rows[..3] }));

        // A link to a beatmap.
        Save("beatmap", () => new BeatmapCardGenerator().Generate(new BeatmapCardData
        {
            Title = "Nhelv", Artist = "Silentroom", DifficultyName = "iniquitatem", Mapper = "Nyxa", Status = "ranked",
            Background = art, LengthSeconds = 271, MaxCombo = 2695, Bpm = 174.6, CircleSize = 4, ApproachRate = 9.6,
            Drain = 6, OverallDifficulty = 9, StarRating = 7.03, Mods = TestMods.Badges("HD", "DT"),
            Presets =
            [
                new PpPresetRow("NM", [new PpPreset(95, 401.2), new PpPreset(98, 455.7), new PpPreset(100, 512.3)]),
                new PpPresetRow("HDDT", [new PpPreset(95, 701.2), new PpPreset(98, 780.9), new PpPreset(100, 866.0)])
            ]
        }));

        // A sent .osr replay.
        Save("replay", () => new ReplayCardGenerator().Generate(new ReplayCardData
        {
            Title = "Nhelv", Artist = "Silentroom", DifficultyName = "iniquitatem", Mapper = "Nyxa", Status = "ranked",
            Background = art, LengthSeconds = 271, MaxCombo = 2695, Bpm = 174.6, CircleSize = 4, ApproachRate = 9.6,
            Drain = 6, OverallDifficulty = 9, StarRating = 7.03, Mods = TestMods.Badges("HD", "DT:1.2", "ZZ"), Score = 917_561,
            MaxScore = 1_279_200, Rank = "SH", AccuracyPercent = 97.12, Combo = 2693, Pp = 534.33,
            FullComboPp = 540.98, PerfectPp = 645.39, Hits = [("300", 2032), ("100", 98), ("50", 1), ("Miss", 0)]
        }));

        // /videopreview and the thumbnail of /postvideo.
        Save("videopreview", () => new ScorePreviewGenerator().Generate(new ScorePreviewData
        {
            BeatmapTitle = "Silentroom - Nhelv", DifficultyName = "iniquitatem", Username = "Shoukko", Rank = "SH",
            BackgroundImage = art, AvatarImage = art, CountryCode = "UZ", CountryRank = 12, IsFullCombo = false,
            Misses = 1, PerformancePoints = 534.33, Combo = 2693, AccuracyPercent = 97.12, StarRating = 7.03,
            Bpm = 174.6, Mods = ["HD", "DT"]
        }, new ScorePreviewText([new ScorePreviewTextRun("7.03 ⭐ Shoukko | Первый HDDT пасс", "#FFFFFF", 0.25f)])));

        // The /start question about the reply style.
        Save("start-reply-style", () => new ReplyStyleExamplesGenerator().Generate(art, art, "Текст", "Картинки"));
    }

    private static ScoreCardData Score(byte[]? background, string rank, double pp, double? completion, string title,
        OsuGameMode mode = OsuGameMode.Osu, (string, int)[]? hits = null) => new()
    {
        Background = background,
        Mode = mode,
        Title = title,
        Version = "iniquitatem",
        StarRating = 7.03,
        Status = "loved",
        CompletionPercent = completion,
        Rank = rank,
        Mods = TestMods.Badges("HD", "DT:1.2"),
        Score = 917_561,
        MaxScore = 1_279_200,
        AccuracyPercent = 97.12,
        Combo = 2693,
        MaxCombo = 2695,
        Pp = pp,
        FullComboPp = pp * 1.1,
        PerfectPp = pp * 1.25,
        Hits = hits ?? [("300", 2032), ("100", 98), ("50", 1), ("Miss", 0)]
    };
}
