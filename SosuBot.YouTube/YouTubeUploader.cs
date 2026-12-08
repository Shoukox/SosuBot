using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SosuBot.YouTube;

/// <summary>A video file with what YouTube shows about it. The thumbnail is a JPEG or PNG of at most 2 MB.</summary>
public sealed record YouTubeVideo(string FilePath, string Title, string Description, byte[]? Thumbnail = null);

/// <summary>The uploaded video; a thumbnail YouTube refused does not undo the upload.</summary>
public sealed record YouTubeUploadResult(string VideoId, string? ThumbnailError)
{
    public string Url => $"https://youtu.be/{VideoId}";
}

/// <summary>A refusal of Google: the HTTP status and Google's own explanation.</summary>
public sealed class YouTubeException(string message, int? statusCode = null) : Exception(message)
{
    public int? StatusCode { get; } = statusCode;
}

/// <summary>
/// Uploads videos to the channel of <see cref="YouTubeConfiguration" /> through the YouTube Data API v3: an access
/// token from the refresh token, a resumable upload session, the file in one request, then the thumbnail.
/// </summary>
public sealed class YouTubeUploader(HttpClient http, YouTubeConfiguration configuration)
{
    private const string TokenUrl = "https://oauth2.googleapis.com/token";
    private const string UploadUrl =
        "https://www.googleapis.com/upload/youtube/v3/videos?uploadType=resumable&part=snippet,status";
    private const string ThumbnailUrl = "https://www.googleapis.com/upload/youtube/v3/thumbnails/set?videoId=";

    public bool IsConfigured => configuration.IsConfigured;

    public async Task<YouTubeUploadResult> UploadAsync(YouTubeVideo video, CancellationToken cancellationToken)
    {
        if (!configuration.IsConfigured)
            throw new InvalidOperationException("YouTubeConfiguration is not filled in.");

        string accessToken = await GetAccessTokenAsync(cancellationToken);
        Uri session = await StartSessionAsync(video, accessToken, cancellationToken);
        string videoId = await SendFileAsync(session, video.FilePath, accessToken, cancellationToken);

        string? thumbnailError = null;
        if (video.Thumbnail is { Length: > 0 } thumbnail)
        {
            try
            {
                await SetThumbnailAsync(videoId, thumbnail, accessToken, cancellationToken);
            }
            catch (YouTubeException exception)
            {
                thumbnailError = exception.Message;
            }
        }

        return new YouTubeUploadResult(videoId, thumbnailError);
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = configuration.ClientId.Trim(),
            ["client_secret"] = configuration.ClientSecret.Trim(),
            ["refresh_token"] = configuration.RefreshToken.Trim(),
            ["grant_type"] = "refresh_token"
        });
        using HttpResponseMessage response = await http.PostAsync(TokenUrl, content, cancellationToken);
        JsonObject body = await ReadAsync(response, cancellationToken);
        return body["access_token"]?.GetValue<string>()
               ?? throw new YouTubeException("Google gave no access token.", (int)response.StatusCode);
    }

    private async Task<Uri> StartSessionAsync(YouTubeVideo video, string accessToken, CancellationToken cancellationToken)
    {
        long length = new FileInfo(video.FilePath).Length;
        var metadata = new
        {
            snippet = new
            {
                title = YouTubeText.Title(video.Title),
                description = YouTubeText.Description(video.Description),
                categoryId = configuration.CategoryId
            },
            status = new { privacyStatus = configuration.PrivacyStatus, selfDeclaredMadeForKids = false }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, UploadUrl)
        {
            Content = JsonContent.Create(metadata)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Add("X-Upload-Content-Type", "video/mp4");
        request.Headers.Add("X-Upload-Content-Length", length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
        await ReadAsync(response, cancellationToken);
        return response.Headers.Location
               ?? throw new YouTubeException("YouTube opened no upload session.", (int)response.StatusCode);
    }

    private async Task<string> SendFileAsync(Uri session, string path, string accessToken,
        CancellationToken cancellationToken)
    {
        await using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var request = new HttpRequestMessage(HttpMethod.Put, session) { Content = new StreamContent(file) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("video/mp4");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using HttpResponseMessage response =
            await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
        JsonObject body = await ReadAsync(response, cancellationToken);
        return body["id"]?.GetValue<string>()
               ?? throw new YouTubeException("YouTube did not say the video's id.", (int)response.StatusCode);
    }

    private async Task SetThumbnailAsync(string videoId, byte[] thumbnail, string accessToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, ThumbnailUrl + Uri.EscapeDataString(videoId))
        {
            Content = new ByteArrayContent(thumbnail)
        };
        bool png = thumbnail.Length > 4 && thumbnail[0] == 0x89 && thumbnail[1] == (byte)'P';
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(png ? "image/png" : "image/jpeg");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
        await ReadAsync(response, cancellationToken);
    }

    /// <summary>The JSON of a successful answer; for a refusal, Google's explanation as a <see cref="YouTubeException" />.</summary>
    private static async Task<JsonObject> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string text = await response.Content.ReadAsStringAsync(cancellationToken);
        JsonObject? body = null;
        try
        {
            body = text.Length == 0 ? null : JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
        }

        if (response.IsSuccessStatusCode)
            return body ?? [];

        // The token endpoint answers {"error": "invalid_grant", "error_description": …}, the API
        // {"error": {"message": …, "errors": [{"reason": …}]}}.
        string? message = body?["error"] switch
        {
            JsonObject error => error["message"]?.ToString() is { } apiMessage &&
                                error["errors"]?[0]?["reason"]?.ToString() is { } reason
                ? $"{apiMessage} ({reason})"
                : error["message"]?.ToString(),
            JsonValue error => body["error_description"]?.ToString() is { } description
                ? $"{error} ({description})"
                : error.ToString(),
            _ => null
        };
        throw new YouTubeException(
            $"{(int)response.StatusCode} {response.ReasonPhrase}: {message ?? (text.Length > 300 ? text[..300] : text)}",
            (int)response.StatusCode);
    }
}
