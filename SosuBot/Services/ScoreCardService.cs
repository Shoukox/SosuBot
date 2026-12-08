using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Models;
using SosuBot.PerformanceCalculator;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using SosuBot.Extensions;
using SosuBot.Helpers.OutputText;
using SosuBot.Helpers;

namespace SosuBot.Services;

/// <summary>Draws the /scorep picture: the statistics of a score over the background of its beatmap.</summary>
public sealed class ScoreCardService(
    CachingHelper cachingHelper,
    PlayEvaluator evaluator,
    ScoreCardGenerator generator,
    BanchoApiV2 osuApi,
    ILogger<ScoreCardService> logger)
{
    public async Task<MemoryStream> GenerateAsync(Score score, BeatmapExtended beatmap, BeatmapsetExtended? beatmapset,
        Playmode mode, CancellationToken cancellationToken)
    {
        Task<byte[]?> background = DownloadBackgroundAsync(beatmap.BeatmapsetId, cancellationToken);
        PlayEvaluation evaluation = await evaluator.EvaluateAsync(Play.FromScore(score, mode), beatmap, cancellationToken);
        // The API keeps the grade a failed score would have had; osu! shows F, and so does /last.
        string rank = ScoreFormat.RankOf(score.Rank, score.Passed);

        // Like /last: the website's rating with these mods when the bot could not evaluate the play itself.
        double? stars = evaluation.StarRating;
        if (stars is null && beatmap.Id is { } beatmapId)
            stars = (await OsuStarRatings.GetAsync(osuApi, beatmapId, mode, score.Mods, logger, cancellationToken)).Stars;

        return generator.Generate(new ScoreCardData
        {
            Background = await background,
            Mode = (OsuGameMode)mode,
            Title = beatmapset?.Title ?? score.Beatmapset?.Title ?? "",
            Version = beatmap.Version ?? "",
            StarRating = stars,
            Status = beatmap.Status ?? "",
            CompletionPercent = rank == "F" ? score.CompletionPercent(beatmap, mode) : null,
            Rank = rank,
            Mods = ModBadges.Of(score.Mods, mode),
            Score = score.TotalScore ?? 0,
            MaxScore = evaluation.MaxScore,
            AccuracyPercent = (score.Accuracy ?? 0) * 100,
            Combo = score.MaxCombo ?? 0,
            MaxCombo = evaluation.MaxCombo ?? beatmap.MaxCombo ?? 0,
            Pp = evaluation.Pp ?? score.Pp,
            FullComboPp = evaluation.IfFcPp,
            PerfectPp = evaluation.SsPp,
            Hits = Calculators.Hits.Labelled((score.Statistics ?? new ScoreStatistics()).ToStatistics(), mode)
        });
    }

    /// <summary>
    /// The caption under a score card: the player, the beatmap as a link, and when the score was set with a link to it.
    /// <paramref name="when" /> replaces the date, e.g. «5 minutes ago» in /last, and <paramref name="mode" /> stands
    /// after the player as in the text of /last.
    /// </summary>
    public static string Caption(int playerId, string playerName, Score score, BeatmapExtended beatmap,
        BeatmapsetExtended? beatmapset, ScoreHelper scoreHelper, string? when = null, Playmode? mode = null) =>
        $"🎮 {UserHelper.GetUserProfileUrlWrappedInUsernameString(playerId, $"<b>{playerName.EncodeHtml()}</b>")}" +
        $"{(mode is { } shown ? $" (<i>{shown.ToGamemode()}</i>)" : "")}\n" +
        $"🗺 <a href=\"{beatmap.Url}\">{beatmapset?.Title.EncodeHtml()} [{beatmap.Version.EncodeHtml()}]</a>\n" +
        $"📅 {when ?? $"{score.EndedAt:dd.MM.yyyy HH:mm}"} | {ScoreText.Link(score.Id!.Value, "link")}";

    /// <summary>The full-size background of the beatmapset, or its wide cover if that one is not available.</summary>
    private async Task<byte[]?> DownloadBackgroundAsync(int? beatmapsetId, CancellationToken cancellationToken)
    {
        if (beatmapsetId is not { } setId)
            return null;

        return await cachingHelper.GetOrCacheBeatmapBackground(setId, cancellationToken);
    }
}
