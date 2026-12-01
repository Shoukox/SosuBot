using SosuBot.Helpers.OutputText;
using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using SosuBot.Helpers;

namespace SosuBot.Services;

public sealed class VideoPreviewService
{
    private const int MaximumAvatarBytes = 5 * 1024 * 1024;
    private const int MaximumBackgroundBytes = 15 * 1024 * 1024;
    private const int MaximumFlagBytes = 1024 * 1024;

    private readonly BanchoApiV2 _osuApi;
    private readonly CachingHelper _cachingHelper;
    private readonly ScorePreviewGenerator _generator;
    private readonly OsuProfileImageService _images;
    private readonly ILogger<VideoPreviewService> _logger;

    public VideoPreviewService(
        BanchoApiV2 osuApi,
        CachingHelper cachingHelper,
        ScorePreviewGenerator generator,
        OsuProfileImageService images,
        ILogger<VideoPreviewService> logger)
    {
        _osuApi = osuApi;
        _cachingHelper = cachingHelper;
        _generator = generator;
        _images = images;
        _logger = logger;
    }

    public async Task<VideoPreviewGenerationResult> GenerateAsync(long scoreId, ScorePreviewText text,
        CancellationToken cancellationToken = default)
    {
        try
        {
            Score? score = await _cachingHelper.GetOrCacheScore(scoreId, _osuApi)
                .WaitAsync(cancellationToken);
            if (score is null)
                return VideoPreviewGenerationResult.ScoreNotFound();

            if (score.UserId is null || score.BeatmapId is null)
                return VideoPreviewGenerationResult.MissingData();

            BeatmapExtended? beatmap = await _cachingHelper.GetOrCacheBeatmap(score.BeatmapId.Value, _osuApi,
                cancellationToken);
            if (beatmap?.Id is null || beatmap.BeatmapsetId is null || string.IsNullOrWhiteSpace(beatmap.Version))
                return VideoPreviewGenerationResult.MissingData();

            BeatmapsetExtended? beatmapset = await _cachingHelper.GetOrCacheBeatmapset(
                    beatmap.BeatmapsetId.Value, _osuApi)
                .WaitAsync(cancellationToken);
            if (beatmapset is null || string.IsNullOrWhiteSpace(beatmapset.Title))
                return VideoPreviewGenerationResult.MissingData();

            GetUserResponse? userResponse = await _osuApi.Users.GetUser(
                score.UserId.Value.ToString(),
                new GetUserQueryParameters(),
                cancellationToken: cancellationToken);
            UserExtend? user = userResponse?.UserExtend;
            if (user is null || string.IsNullOrWhiteSpace(user.Username))
                return VideoPreviewGenerationResult.MissingData();

            string[] mods = ModsText.Acronyms(score.Mods);
            var mode = Modes.FromId(score.RulesetId) ?? Modes.FromId(beatmap.ModeInt) ?? Playmode.Osu;
            OsuStarRatings.Rating rating = await OsuStarRatings.GetAsync(_osuApi, beatmap.Id.Value, mode, score.Mods,
                _logger, cancellationToken);
            double bpm = ModdedBeatmap.Of(beatmap, mode, (score.Mods ?? []).ToOsuMods(mode)).Bpm;
            double starRating = rating.Stars ?? score.Beatmap?.DifficultyRating ?? beatmap.DifficultyRating ?? 0;

            Task<byte[]?> backgroundTask = _images.DownloadBeatmapBackgroundAsync(beatmap.BeatmapsetId.Value,
                cancellationToken, MaximumBackgroundBytes);
            Task<byte[]?> avatarTask = _images.DownloadImageAsync(user.AvatarUrl, cancellationToken, MaximumAvatarBytes);
            Task<byte[]?> flagTask = _images.DownloadImageAsync(GetFlagUrl(user.CountryCode), cancellationToken,
                MaximumFlagBytes);
            await Task.WhenAll(backgroundTask, avatarTask, flagTask);

            using MemoryStream preview = _generator.Generate(new ScorePreviewData
            {
                BeatmapTitle = beatmapset.Title,
                DifficultyName = beatmap.Version,
                Username = user.Username,
                Rank = ScoreFormat.RankOf(score.Rank, score.Passed),
                BackgroundImage = await backgroundTask,
                AvatarImage = await avatarTask,
                CountryFlagImage = await flagTask,
                CountryCode = user.CountryCode,
                CountryRank = user.Statistics?.CountryRank,
                IsFullCombo = score.IsPerfectCombo ?? false,
                Misses = score.Statistics?.Miss ?? 0,
                PerformancePoints = score.Pp,
                Combo = score.MaxCombo ?? 0,
                AccuracyPercent = (score.Accuracy ?? 0) * 100,
                StarRating = starRating,
                Bpm = bpm,
                Mods = mods
            }, text);

            return VideoPreviewGenerationResult.Success(preview.ToArray());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OsuApiUnavailableException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Could not generate video preview for score {ScoreId}", scoreId);
            return VideoPreviewGenerationResult.Failed();
        }
    }

    private static string? GetFlagUrl(string? countryCode) => string.IsNullOrWhiteSpace(countryCode)
        ? null
        : $"https://osu.ppy.sh/images/flags/{countryCode.ToUpperInvariant()}.png";


}

public enum VideoPreviewGenerationFailure
{
    None,
    ScoreNotFound,
    MissingData,
    Failed
}

public sealed record VideoPreviewGenerationResult(byte[]? Image, VideoPreviewGenerationFailure Failure)
{
    public static VideoPreviewGenerationResult Success(byte[] image) =>
        new(image, VideoPreviewGenerationFailure.None);

    public static VideoPreviewGenerationResult ScoreNotFound() =>
        new(null, VideoPreviewGenerationFailure.ScoreNotFound);

    public static VideoPreviewGenerationResult MissingData() =>
        new(null, VideoPreviewGenerationFailure.MissingData);

    public static VideoPreviewGenerationResult Failed() =>
        new(null, VideoPreviewGenerationFailure.Failed);
}
