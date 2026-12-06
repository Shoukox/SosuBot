using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.PerformanceCalculator;

namespace SosuBot.Services;

/// <summary>One score of /last with everything its row needs.</summary>
public sealed record RecentPlay(Score Score, BeatmapExtended Beatmap, Playmode Mode, Beatmapset? Beatmapset);

/// <summary>Draws lists of scores as one picture: /userbest and its page buttons, /lastbest and /last.</summary>
public sealed class ScoreListCardService(
    OsuProfileImageService images,
    PlayEvaluator evaluator,
    ScoreListCardGenerator generator)
{
    /// <summary>A page of /userbest, each score with its place in the player's best.</summary>
    public MemoryStream BestPage(ILocalization language, IEnumerable<(Score Score, int Number)> scores, Playmode mode,
        int? bestCount) =>
        generator.Generate(BestPageData(language, scores, mode, bestCount, DateTime.UtcNow));

    /// <summary>/lastbest: the newest of the player's best scores, each with its place among them.</summary>
    public MemoryStream LatestBest(ILocalization language, IEnumerable<(Score Score, int Place)> scores, Playmode mode) =>
        generator.Generate(LatestBestData(language, scores, mode, DateTime.UtcNow));

    /// <summary>/last with several scores, each over the cover of its beatmap.</summary>
    public async Task<MemoryStream> RecentAsync(ILocalization language, IReadOnlyList<RecentPlay> plays,
        CancellationToken cancellationToken)
    {
        // A beatmap played several times in a row needs its cover once.
        Dictionary<int, Task<byte[]?>> covers = plays.Select(play => play.Beatmap.BeatmapsetId).OfType<int>().Distinct()
            .ToDictionary(id => id, id => images.DownloadBeatmapCoverAsync(id, cancellationToken));
        var rows = new List<ScoreListRow>();
        foreach ((RecentPlay play, int index) in plays.Select((play, index) => (play, index)))
        {
            PlayEvaluation evaluation = await evaluator.EvaluateAsync(Play.FromScore(play.Score, play.Mode), play.Beatmap,
                cancellationToken);
            byte[]? cover = play.Beatmap.BeatmapsetId is { } id ? await covers[id] : null;
            rows.Add(RecentRow(language, play, index + 1, evaluation, cover, DateTime.UtcNow));
        }

        return generator.Generate(new ScoreListCardData { Title = language.last_title, Rows = rows });
    }

    /// <summary>The caption of a list: the player, the mode and a link to each score by its number.</summary>
    public static string Caption(long playerId, string playerName, Playmode mode,
        IEnumerable<(Score Score, int Number)> scores) =>
        $"🎮 {UserHelper.GetUserProfileUrlWrappedInUsernameString((int)playerId, $"<b>{playerName.EncodeHtml()}</b>")} " +
        $"({mode.ToGamemode()})\n" +
        $"🔗 {string.Join(" | ", scores.Select(entry => ScoreText.Link(entry.Score.Id, $"score{entry.Number}")))}";

    public static ScoreListCardData BestPageData(ILocalization language, IEnumerable<(Score Score, int Number)> scores,
        Playmode mode, int? bestCount, DateTime nowUtc) => new()
    {
        Title = language.userbest_title,
        Count = bestCount,
        Rows = scores.Select(entry => BestRow(language, entry.Score, entry.Number, mode, nowUtc)).ToArray()
    };

    public static ScoreListCardData LatestBestData(ILocalization language,
        IEnumerable<(Score Score, int Place)> scores, Playmode mode, DateTime nowUtc) => new()
    {
        Title = language.lastBest_title,
        Rows = scores.Select(entry => BestRow(language, entry.Score, entry.Place, mode, nowUtc)).ToArray()
    };

    public static ScoreListRow RecentRow(ILocalization language, RecentPlay play, int number, PlayEvaluation evaluation,
        byte[]? cover, DateTime nowUtc)
    {
        (Score score, BeatmapExtended beatmap, Playmode mode, Beatmapset? beatmapset) = play;
        return new ScoreListRow
        {
            Number = number,
            Rank = ScoreFormat.RankOf(score.Rank, score.Passed),
            Title = beatmapset?.Title ?? "",
            Artist = Artist(language, beatmapset),
            Difficulty = beatmap.Version ?? "",
            When = When(language, score, nowUtc),
            Mods = ModBadges.Of(score.Mods, mode),
            AccuracyPercent = (score.Accuracy ?? 0) * 100d,
            Side = $"{score.MaxCombo ?? 0}x/{evaluation.MaxCombo ?? beatmap.MaxCombo ?? 0}x",
            Detail = string.Join("/", Hits.Labelled((score.Statistics ?? new ScoreStatistics()).ToStatistics(), mode)
                .Select(hit => hit.Count)),
            Pp = evaluation.Pp ?? score.Pp,
            FullComboPp = evaluation.IfFcPp,
            Background = cover
        };
    }

    private static ScoreListRow BestRow(ILocalization language, Score score, int number, Playmode mode, DateTime nowUtc) =>
        new()
    {
        Number = number,
        Rank = ScoreFormat.RankOf(score.Rank, score.Passed),
        Title = score.Beatmapset?.Title ?? "",
        Artist = Artist(language, score.Beatmapset),
        Difficulty = score.Beatmap?.Version ?? "",
        When = When(language, score, nowUtc),
        Mods = ModBadges.Of(score.Mods, mode),
        AccuracyPercent = (score.Accuracy ?? 0) * 100d,
        Side = $"{ScoreFormat.WholePp(score.Weight?.Pp)}pp",
        Detail = score.Weight?.Percentage is { } percentage
            ? language.userbest_weighted.Fill([ScoreFormat.Number(percentage, "0")])
            : "",
        Pp = score.Pp
    };

    private static string Artist(ILocalization language, Beatmapset? beatmapset) =>
        language.userbest_artist.Fill([beatmapset?.Artist ?? ""]);

    private static string When(ILocalization language, Score score, DateTime nowUtc) => score.EndedAt is { } endedAt
        ? LocalizationMessageHelper.WebsiteTimeAgo(language, endedAt.ToUniversalTime(), nowUtc)
        : "";
}
