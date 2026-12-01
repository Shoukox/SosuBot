using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Helpers;

namespace SosuBot.Services;

/// <summary>
///     Downloads a player's profile images from the URLs in their osu! profile: the avatar (<c>avatar_url</c>)
///     and the profile banner (<c>cover_url</c>). Shared by /osucard and the /userw widget.
/// </summary>
public sealed class OsuProfileImageService(IHttpClientFactory httpClientFactory, ILogger<OsuProfileImageService> logger)
{
    private const int MaximumImageBytes = 5 * 1024 * 1024;
    private static readonly Uri OsuBaseUri = new("https://osu.ppy.sh");

    private readonly HttpClient _httpClient = httpClientFactory.CreateClient("CustomHttpClient");

    public Task<byte[]?> DownloadAvatarAsync(User user, CancellationToken cancellationToken = default) =>
        DownloadAsync(user.AvatarUrl, cancellationToken, MaximumImageBytes);

    public Task<byte[]?> DownloadBannerAsync(UserExtend user, CancellationToken cancellationToken = default) =>
        DownloadAsync(user.CoverUrl, cancellationToken, MaximumImageBytes);

    /// <summary>Any osu! image, such as a country flag; <c>null</c> if it is too large or unavailable.</summary>
    public Task<byte[]?> DownloadImageAsync(string? imageUrl, CancellationToken cancellationToken = default,
        int maximumBytes = MaximumImageBytes) =>
        DownloadAsync(imageUrl, cancellationToken, maximumBytes);

    /// <summary>The wide banner of a beatmapset (<c>cover@2x</c>).</summary>
    public Task<byte[]?> DownloadBeatmapCoverAsync(int beatmapsetId, CancellationToken cancellationToken = default) =>
        DownloadAsync(OsuConstants.BeatmapCover(beatmapsetId, "cover@2x"), cancellationToken, MaximumImageBytes);

    /// <summary>
    /// The background of a beatmapset at full size for a large picture: the 1920-wide one, else the original upload,
    /// else the wide banner.
    /// </summary>
    public async Task<byte[]?> DownloadBeatmapBackgroundAsync(int beatmapsetId, CancellationToken cancellationToken = default,
        int maximumBytes = MaximumImageBytes)
    {
        foreach (string kind in (string[])["fullsize", "raw", "cover@2x"])
        {
            if (await DownloadAsync(OsuConstants.BeatmapCover(beatmapsetId, kind), cancellationToken, maximumBytes) is { } image)
                return image;
        }

        return null;
    }

    /// <summary>The image bytes, or <c>null</c> if the URL is missing, too large or unavailable.</summary>
    private async Task<byte[]?> DownloadAsync(string? imageUrl, CancellationToken cancellationToken, int maximumBytes)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
            return null;

        if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out Uri? uri))
            uri = new Uri(OsuBaseUri, imageUrl);

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(uri,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > maximumBytes)
                return null;

            byte[] content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return content.Length <= maximumBytes ? content : null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not download osu! image from {ImageUrl}", uri);
            return null;
        }
    }
}
