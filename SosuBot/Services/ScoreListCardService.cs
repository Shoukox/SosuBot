using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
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
using SosuBot.Helpers;

namespace SosuBot.Services;

/// <summary>One score of /last with everything its row needs.</summary>
public sealed record RecentPlay(Score Score, BeatmapExtended Beatmap, Playmode Mode, Beatmapset? Beatmapset);

/// <summary>What a row of best scores needs besides the score: its beatmap's cover and star rating with the mods.</summary>
public sealed record RowArt(byte[]? Cover, double? Stars);

/// <summary>Draws lists of scores as one picture: /userbest and its page buttons, /lastbest and /last.</summary>
public sealed class ScoreListCardService(
    CachingHelper cachingHelper,
    PlayEvaluator evaluator,
    ScoreListCardGenerator generator,
    BanchoApiV2 osuApi,
    ILogger<ScoreListCardService> logger)
{
    /// <summary>Mods that never change a beatmap's star rating: a score with only these has the rating of the website.</summary>
    private static readonly HashSet<string> ModsWithoutDifficulty = ["CL", "NF", "SD", "PF"];

    /// <summary>A page of /userbest, each score with its place in the player's best, over its beatmap's cover.</summary>
    public async Task<MemoryStream> BestPageAsync(ILocalization language, IEnumerable<(Score Score, int Number)> scores,
        Playmode mode, int? bestCount, CancellationToken cancellationToken)
    {
        (Score Score, int Number)[] list = scores.ToArray();
        RowArt[] art = await ArtAsync(list.Select(entry => entry.Score).ToArray(), mode, cancellationToken);
        return generator.Generate(BestPageData(language, list, mode, bestCount, DateTime.UtcNow, art));
    }

    /// <summary>/lastbest: the newest of the player's best scores, each with its place among them.</summary>
    public async Task<MemoryStream> LatestBestAsync(ILocalization language, IEnumerable<(Score Score, int Place)> scores,
        Playmode mode, CancellationToken cancellationToken)
    {
        (Score Score, int Place)[] list = scores.ToArray();
        RowArt[] art = await ArtAsync(list.Select(entry => entry.Score).ToArray(), mode, cancellationToken);
        return generator.Generate(LatestBestData(language, list, mode, DateTime.UtcNow, art));
    }

    /// <summary>The covers (each beatmapset's once) and the star ratings of best scores, all at once.</summary>
    private async Task<RowArt[]> ArtAsync(Score[] scores, Playmode mode, CancellationToken cancellationToken)
    {
        Dictionary<int, Task<byte[]?>> covers = scores
            .Select(score => score.Beatmap?.BeatmapsetId ?? score.Beatmapset?.Id).OfType<int>().Distinct()
            .ToDictionary(id => id, id => cachingHelper.GetOrCacheBeatmapCover(id, cancellationToken));
        Task<double?>[] stars = scores.Select(score => StarsAsync(score, mode, cancellationToken)).ToArray();
        await Task.WhenAll(covers.Values.Cast<Task>().Concat(stars));

        return scores.Select((score, i) => new RowArt(
            (score.Beatmap?.BeatmapsetId ?? score.Beatmapset?.Id) is { } id ? covers[id].Result : null,
            stars[i].Result)).ToArray();
    }

    /// <summary>
    /// The website's rating when the mods cannot change it and the beatmap is in the score's mode; otherwise the
    /// rating with the mods, as /last asks for it.
    /// </summary>
    private async Task<double?> StarsAsync(Score score, Playmode mode, CancellationToken cancellationToken)
    {
        double? plain = score.Beatmap?.DifficultyRating;
        bool sameMode = Modes.FromOsu(score.Beatmap?.Mode) is not { } beatmapMode || beatmapMode == mode;
        if (sameMode && (score.Mods ?? []).All(mod => ModsWithoutDifficulty.Contains(mod.Acronym ?? "")))
            return plain;
        if ((score.BeatmapId ?? score.Beatmap?.Id) is not { } beatmapId)
            return sameMode ? plain : null;

        OsuStarRatings.Rating rating =
            await OsuStarRatings.GetAsync(osuApi, beatmapId, mode, score.Mods, logger, cancellationToken);
        return rating.Stars ?? (sameMode ? plain : null);
    }

    /// <summary>/last with several scores, each over the cover of its beatmap.</summary>
    public async Task<MemoryStream> RecentAsync(ILocalization language, IReadOnlyList<RecentPlay> plays,
        CancellationToken cancellationToken)
    {
        // A beatmap played several times in a row needs its cover once.
        Dictionary<int, Task<byte[]?>> covers = plays.Select(play => play.Beatmap.BeatmapsetId).OfType<int>().Distinct()
            .ToDictionary(id => id, id => cachingHelper.GetOrCacheBeatmapCover(id, cancellationToken));
        var rows = new List<ScoreListRow>();
        foreach ((RecentPlay play, int index) in plays.Select((play, index) => (play, index)))
        {
            PlayEvaluation evaluation = await evaluator.EvaluateAsync(Play.FromScore(play.Score, play.Mode), play.Beatmap,
                cancellationToken);
            // Like /last: the website's rating with these mods when the bot could not evaluate the play itself.
            double? stars = evaluation.StarRating;
            if (stars is null && play.Beatmap.Id is { } beatmapId)
                stars = (await OsuStarRatings.GetAsync(osuApi, beatmapId, play.Mode, play.Score.Mods, logger,
                    cancellationToken)).Stars;
            byte[]? cover = play.Beatmap.BeatmapsetId is { } id ? await covers[id] : null;
            rows.Add(RecentRow(language, play, index + 1, evaluation, cover, DateTime.UtcNow, stars));
        }

        return generator.Generate(new ScoreListCardData { Title = language.last_title, Rows = rows });
    }

    /// <summary>The caption of a list: the player, the mode and a link to each score by its number.</summary>
    public static string Caption(long playerId, string playerName, Playmode mode,
        IEnumerable<(Score Score, int Number)> scores) =>
        $"🎮 {UserHelper.GetUserProfileUrlWrappedInUsernameString((int)playerId, $"<b>{playerName.EncodeHtml()}</b>")} " +
        $"({mode.ToGamemode()})\n" +
        $"🔗 {string.Join(" | ", scores.Select(entry => ScoreText.Link(entry.Score.Id, $"score{entry.Number}")))}";

    /// <param name="art">The cover and the star rating of each score, in the order of the scores.</param>
    public static ScoreListCardData BestPageData(ILocalization language, IEnumerable<(Score Score, int Number)> scores,
        Playmode mode, int? bestCount, DateTime nowUtc, IReadOnlyList<RowArt>? art = null) => new()
    {
        Title = language.userbest_title,
        Count = bestCount,
        Rows = scores.Select((entry, i) => BestRow(language, entry.Score, entry.Number, mode, nowUtc, art?[i])).ToArray()
    };

    /// <param name="art">The cover and the star rating of each score, in the order of the scores.</param>
    public static ScoreListCardData LatestBestData(ILocalization language,
        IEnumerable<(Score Score, int Place)> scores, Playmode mode, DateTime nowUtc,
        IReadOnlyList<RowArt>? art = null) => new()
    {
        Title = language.lastBest_title,
        Rows = scores.Select((entry, i) => BestRow(language, entry.Score, entry.Place, mode, nowUtc, art?[i])).ToArray()
    };

    public static ScoreListRow RecentRow(ILocalization language, RecentPlay play, int number, PlayEvaluation evaluation,
        byte[]? cover, DateTime nowUtc, double? stars = null)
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
            StarRating = stars ?? evaluation.StarRating,
            Status = beatmap.Status ?? "",
            Pp = evaluation.Pp ?? score.Pp,
            FullComboPp = evaluation.IfFcPp,
            Background = cover
        };
    }

    private static ScoreListRow BestRow(ILocalization language, Score score, int number, Playmode mode, DateTime nowUtc,
        RowArt? art) => new()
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
        StarRating = art?.Stars,
        Status = score.Beatmap?.Status ?? score.Beatmapset?.Status ?? "",
        Pp = score.Pp,
        Background = art?.Cover
    };

    private static string Artist(ILocalization language, Beatmapset? beatmapset) =>
        language.userbest_artist.Fill([beatmapset?.Artist ?? ""]);

    private static string When(ILocalization language, Score score, DateTime nowUtc) => score.EndedAt is { } endedAt
        ? LocalizationMessageHelper.WebsiteTimeAgo(language, endedAt.ToUniversalTime(), nowUtc)
        : "";
}
