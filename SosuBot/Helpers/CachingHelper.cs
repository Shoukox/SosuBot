using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using OsuApi;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Services;

namespace SosuBot.Helpers
{
    /// <summary>
    ///     Everything the bot fetches from osu! more than once goes through here: beatmaps, beatmapsets, scores by id, and
    ///     the images of beatmaps and players. Images come from <see cref="OsuProfileImageService" />; one that could not
    ///     be downloaded is not cached, so the next request tries again.
    /// </summary>
    public class CachingHelper(HybridCache cache, OsuProfileImageService images, ILogger<CachingHelper> logger)
    {
        /// <summary>The largest image the cache keeps (<c>HybridCacheOptions.MaximumPayloadBytes</c>): a big background.</summary>
        public const int MaximumImageBytes = 16 * 1024 * 1024;

        /// <summary>The wide banner of a beatmapset (<c>cover@2x</c>), as the photo of an answer or behind a row.</summary>
        public Task<byte[]?> GetOrCacheBeatmapCover(int beatmapsetId, CancellationToken cancellationToken = default) =>
            GetOrCacheImage($"beatmapsetcover:{beatmapsetId}", TimeSpan.FromHours(24),
                token => images.DownloadBeatmapCoverAsync(beatmapsetId, token), cancellationToken);

        /// <summary>The full-size background of a beatmapset (<see cref="OsuProfileImageService.DownloadBeatmapBackgroundAsync" />).</summary>
        public Task<byte[]?> GetOrCacheBeatmapBackground(int beatmapsetId, CancellationToken cancellationToken = default) =>
            GetOrCacheImage($"beatmapsetbackground:{beatmapsetId}", TimeSpan.FromHours(24),
                token => images.DownloadBeatmapBackgroundAsync(beatmapsetId, token, MaximumImageBytes), cancellationToken);

        /// <summary>A player's avatar. Its address changes with the avatar, so the address is the key.</summary>
        public Task<byte[]?> GetOrCacheAvatar(User user, CancellationToken cancellationToken = default) =>
            string.IsNullOrWhiteSpace(user.AvatarUrl)
                ? Task.FromResult<byte[]?>(null)
                : GetOrCacheImage($"avatar:{user.AvatarUrl}", TimeSpan.FromHours(6),
                    token => images.DownloadAvatarAsync(user, token), cancellationToken);

        /// <summary>A player's profile banner, by its address like the avatar.</summary>
        public Task<byte[]?> GetOrCacheBanner(UserExtend user, CancellationToken cancellationToken = default) =>
            string.IsNullOrWhiteSpace(user.CoverUrl)
                ? Task.FromResult<byte[]?>(null)
                : GetOrCacheImage($"banner:{user.CoverUrl}", TimeSpan.FromHours(6),
                    token => images.DownloadBannerAsync(user, token), cancellationToken);

        private async Task<byte[]?> GetOrCacheImage(string key, TimeSpan expiration,
            Func<CancellationToken, Task<byte[]?>> download, CancellationToken cancellationToken)
        {
            try
            {
                return await cache.GetOrCreateAsync(
                    key,
                    async token =>
                    {
                        logger.LogInformation("Downloading image {Key}", key);
                        return await download(token) ?? throw new ImageUnavailableException();
                    },
                    options: new HybridCacheEntryOptions { Expiration = expiration },
                    cancellationToken: cancellationToken);
            }
            catch (ImageUnavailableException)
            {
                return null;
            }
        }

        /// <summary>Thrown out of the cache's factory so that a missing image is not cached.</summary>
        private sealed class ImageUnavailableException : Exception;

        public async Task<BeatmapExtended?> GetOrCacheBeatmap(int beatmapId, Api api,
            CancellationToken cancellationToken = default)
        {
            BanchoApiV2 osuApiV2 = (BanchoApiV2)api;

            string key = $"beatmap:{beatmapId}";

            try
            {
                return await cache.GetOrCreateAsync(
                    key,
                    async token =>
                    {
                        logger?.LogInformation($"Getting beatmap infos ({beatmapId}) via osuApi");
                        GetBeatmapResponse? response = await osuApiV2.Beatmaps.GetBeatmap(beatmapId, token);
                        return response?.BeatmapExtended ?? throw new InvalidOperationException($"Beatmap {beatmapId} not found.");
                    },
                    options: new HybridCacheEntryOptions { Expiration = TimeSpan.FromHours(1) },
                    cancellationToken: cancellationToken
                );
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        public async Task<BeatmapsetExtended?> GetOrCacheBeatmapset(int beatmapsetId, Api api)
        {
            BanchoApiV2 osuApiV2 = (BanchoApiV2)api;

            string key = $"beatmapset:{beatmapsetId}";

            try
            {

                return await cache.GetOrCreateAsync(
                    key,
                    async token =>
                    {
                        logger?.LogInformation($"Getting beatmapset infos ({beatmapsetId}) via osuApi");
                        BeatmapsetExtended response = await osuApiV2.Beatmapsets.GetBeatmapset(beatmapsetId);
                        return response ?? throw new InvalidOperationException($"Beatmapset {beatmapsetId} not found.");
                    },
                    options: new HybridCacheEntryOptions { Expiration = TimeSpan.FromHours(1) }
                );
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        public async Task<Score?> GetOrCacheScore(long scoreId, Api api)
        {
            BanchoApiV2 osuApiV2 = (BanchoApiV2)api;

            string key = $"score:{scoreId}";

            try
            {
                return await cache.GetOrCreateAsync(
                    key,
                    async token =>
                    {
                        logger?.LogInformation($"Getting score infos ({scoreId}) via osuApi");
                        Score? response = await osuApiV2.Scores.GetScore(scoreId);
                        return response ?? throw new InvalidOperationException($"Score {scoreId} not found.");
                    },
                    options: new HybridCacheEntryOptions { Expiration = TimeSpan.FromDays(7) }
                );
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }
}
