using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging;
using SosuBot.Graphics;
using SosuBot.YouTube;

namespace SosuBot.Services;

public enum PostVideoUploadOutcome
{
    Uploaded,
    AlreadyUploaded,
    InProgress,
    NotConfigured,
    FilesMissing,
    Failed
}

/// <param name="Url">The video on YouTube, when it is there.</param>
/// <param name="Error">Why the upload or its thumbnail failed, as Google put it.</param>
public sealed record PostVideoUpload(PostVideoUploadOutcome Outcome, string? Url = null, string? Error = null);

/// <summary>
/// Uploads what /postvideo made (<see cref="PostVideoArtifactService.DirectoryOf" />) to the channel of
/// <see cref="YouTubeConfiguration" />: video.mp4 with title.txt, description.txt and preview.png as its thumbnail.
/// A video goes up once: the link is kept next to it in youtube.txt, and a second click while it uploads waits for
/// nothing.
/// </summary>
public sealed class PostVideoUploadService(YouTubeUploader uploader, ILogger<PostVideoUploadService> logger)
{
    public const string LinkFileName = "youtube.txt";

    private static readonly ConcurrentDictionary<long, byte> Uploading = new();

    public bool IsConfigured => uploader.IsConfigured;

    public async Task<PostVideoUpload> UploadAsync(long scoreId, CancellationToken cancellationToken)
    {
        if (!uploader.IsConfigured)
            return new PostVideoUpload(PostVideoUploadOutcome.NotConfigured);

        string directory = PostVideoArtifactService.DirectoryOf(scoreId);
        string linkPath = Path.Combine(directory, LinkFileName);
        if (File.Exists(linkPath))
            return new PostVideoUpload(PostVideoUploadOutcome.AlreadyUploaded,
                (await File.ReadAllTextAsync(linkPath, cancellationToken)).Trim());

        string videoPath = Path.Combine(directory, PostVideoArtifactService.VideoFileName);
        string titlePath = Path.Combine(directory, PostVideoArtifactService.TitleFileName);
        string descriptionPath = Path.Combine(directory, PostVideoArtifactService.DescriptionFileName);
        if (!File.Exists(videoPath) || !File.Exists(titlePath) || !File.Exists(descriptionPath))
            return new PostVideoUpload(PostVideoUploadOutcome.FilesMissing);

        if (!Uploading.TryAdd(scoreId, 0))
            return new PostVideoUpload(PostVideoUploadOutcome.InProgress);

        try
        {
            var video = new YouTubeVideo(videoPath,
                await File.ReadAllTextAsync(titlePath, cancellationToken),
                await File.ReadAllTextAsync(descriptionPath, cancellationToken),
                await ThumbnailAsync(directory, cancellationToken));
            logger.LogInformation("Uploading the video of score {ScoreId} to YouTube", scoreId);
            YouTubeUploadResult result = await uploader.UploadAsync(video, cancellationToken);
            await File.WriteAllTextAsync(linkPath, result.Url, cancellationToken);
            if (result.ThumbnailError is not null)
                logger.LogWarning("YouTube refused the thumbnail of {Url}: {Error}", result.Url, result.ThumbnailError);

            return new PostVideoUpload(PostVideoUploadOutcome.Uploaded, result.Url, result.ThumbnailError);
        }
        catch (Exception exception) when (exception is YouTubeException or HttpRequestException or IOException ||
                                          exception is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Could not upload the video of score {ScoreId} to YouTube", scoreId);
            return new PostVideoUpload(PostVideoUploadOutcome.Failed, Error: exception.Message);
        }
        finally
        {
            Uploading.TryRemove(scoreId, out _);
        }
    }

    /// <summary>The preview as a JPEG small enough for YouTube; without a readable one YouTube picks a frame.</summary>
    private async Task<byte[]?> ThumbnailAsync(string directory, CancellationToken cancellationToken)
    {
        string path = Path.Combine(directory, PostVideoArtifactService.PreviewFileName);
        if (!File.Exists(path))
            return null;

        try
        {
            return Thumbnails.Jpeg(await File.ReadAllBytesAsync(path, cancellationToken));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The preview {Path} is not a thumbnail", path);
            return null;
        }
    }

    /// <summary>The data of the question's buttons: «ytupload 123 yes» and «ytupload 123 no».</summary>
    public static string ButtonData(long scoreId, bool upload) =>
        $"{CallbackCommand} {scoreId.ToString(CultureInfo.InvariantCulture)} {(upload ? "yes" : "no")}";

    public const string CallbackCommand = "ytupload";

    /// <summary>The score and the answer from a button's data; <c>null</c> for anything else.</summary>
    public static (long ScoreId, bool Upload)? ParseButton(string? data)
    {
        string[] parts = (data ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts is not [CallbackCommand, var id, "yes" or "no"] ||
            !long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out long scoreId))
            return null;

        return (scoreId, parts[2] == "yes");
    }
}
