using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using SosuBot.Localization.Languages;
using SosuBot.Services;
using SosuBot.TelegramHandlers.Callbacks;
using SosuBot.YouTube;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>The video of /postvideo on YouTube, and the text of its preview.</summary>
public sealed class PostVideoYouTubeTests
{
    private static YouTubeConfiguration Configured => new()
    {
        ChannelUrl = "https://www.youtube.com/@channel", ClientId = "id", ClientSecret = "secret", RefreshToken = "refresh"
    };

    [Fact]
    public void ThePlaceholdersOfTheTemplateAreNotAConfiguration()
    {
        Assert.True(Configured.IsConfigured);
        Assert.False(new YouTubeConfiguration().IsConfigured);
        Assert.False(new YouTubeConfiguration
        {
            ChannelUrl = "<https://www.youtube.com/@your-channel>", ClientId = "<client id>.apps.googleusercontent.com",
            ClientSecret = "<client secret>", RefreshToken = "<refresh token>"
        }.IsConfigured);
    }

    [Fact]
    public void ATitleIsOneLineOfAtMostAHundredCharactersWithoutAngleBrackets()
    {
        string title = YouTubeText.Title("7.03 ⭐ a<b>\nc " + new string('x', 200));

        Assert.True(title.Length <= YouTubeText.MaximumTitleLength);
        Assert.StartsWith("7.03 ⭐ a‹b› c x", title);
        Assert.EndsWith("…", title);
        Assert.Equal("short", YouTubeText.Title("  short "));
    }

    [Fact]
    public void ADescriptionFitsInFiveThousandBytes()
    {
        string description = YouTubeText.Description(string.Concat(Enumerable.Repeat("Привет <osu> ", 1000)));

        Assert.True(Encoding.UTF8.GetByteCount(description) <= YouTubeText.MaximumDescriptionBytes);
        Assert.DoesNotContain('<', description);
    }

    [Fact]
    public async Task AVideoGoesUpWithItsTitleDescriptionAndThumbnail()
    {
        string path = Path.GetTempFileName();
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4]);
        var google = new FakeGoogle();
        try
        {
            YouTubeUploadResult result = await new YouTubeUploader(new HttpClient(google), Configured)
                .UploadAsync(new YouTubeVideo(path, "Title", "Description", [0xFF, 0xD8, 0xFF]), CancellationToken.None);

            Assert.Equal(("abc123", null), (result.VideoId, result.ThumbnailError));
            Assert.Equal("https://youtu.be/abc123", result.Url);
            Assert.Equal(["POST oauth2.googleapis.com/token", "POST www.googleapis.com/upload/youtube/v3/videos",
                "PUT upload.example/session", "POST www.googleapis.com/upload/youtube/v3/thumbnails/set"], google.Requests);
            JsonNode metadata = JsonNode.Parse(google.Metadata!)!;
            Assert.Equal("Title", metadata["snippet"]!["title"]!.GetValue<string>());
            Assert.Equal("public", metadata["status"]!["privacyStatus"]!.GetValue<string>());
            Assert.Equal(4, google.UploadedBytes);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task GooglesRefusalSaysWhy()
    {
        var google = new FakeGoogle { RefuseToken = true };
        string path = Path.GetTempFileName();
        try
        {
            var exception = await Assert.ThrowsAsync<YouTubeException>(() =>
                new YouTubeUploader(new HttpClient(google), Configured)
                    .UploadAsync(new YouTubeVideo(path, "t", "d"), CancellationToken.None));

            Assert.Contains("invalid_grant (Token has been expired or revoked.)", exception.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TheButtonsCarryTheScoreAndTheAnswer()
    {
        string upload = PostVideoUploadService.ButtonData(4_987_654_321, upload: true);

        Assert.Equal((4_987_654_321L, true), PostVideoUploadService.ParseButton(upload));
        Assert.Equal((4_987_654_321L, false),
            PostVideoUploadService.ParseButton(PostVideoUploadService.ButtonData(4_987_654_321, upload: false)));
        Assert.True(Encoding.UTF8.GetByteCount(upload) <= 64);
        Assert.Null(PostVideoUploadService.ParseButton("ytupload -1 yes"));
        Assert.Null(PostVideoUploadService.ParseButton("ytupload 1 maybe"));
    }

    [Fact]
    public void AnUploadSaysWhereTheVideoIs()
    {
        string text = PostVideoUploadCallback.Text(new Russian(),
            new PostVideoUpload(PostVideoUploadOutcome.Uploaded, "https://youtu.be/abc", "no <thumbnails>"));

        Assert.Contains("https://youtu.be/abc", text);
        Assert.Contains("no &lt;thumbnails&gt;", text);
    }

    [Fact]
    public void AThumbnailIsAJpegYouTubeTakes()
    {
        using Image<Rgba32> noise = new(2560, 1440);
        var random = new Random(1);
        noise.ProcessPixelRows(rows =>
        {
            for (var y = 0; y < rows.Height; y++)
            foreach (ref Rgba32 pixel in rows.GetRowSpan(y))
                pixel = new Rgba32((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
        });
        using var png = new MemoryStream();
        noise.SaveAsPng(png);

        byte[] jpeg = Thumbnails.Jpeg(png.ToArray(), 1_500_000);
        using Image<Rgba32> thumbnail = Image.Load<Rgba32>(jpeg);

        Assert.True(jpeg.Length <= 1_500_000);
        Assert.Equal((1920, 1080), (thumbnail.Width, thumbnail.Height));
    }

    /// <summary>Quicksand has neither Cyrillic nor ⭐: without the fallback fonts every such text is the same boxes.</summary>
    [Theory]
    [InlineData("Привет", "Тевирп")]
    [InlineData("⭐", "✦")]
    public void ThePreviewDrawsLettersQuicksandLacks(string text, string sameLength)
    {
        Assert.NotEqual(Draw(text), Draw(sameLength));

        static string Draw(string bottomText)
        {
            using MemoryStream picture = new ScorePreviewGenerator().Generate(new ScorePreviewData
            {
                BeatmapTitle = "Nhelv", DifficultyName = "iniquitatem", Username = "Shoukko", Rank = "S",
                AccuracyPercent = 99, StarRating = 7, Bpm = 175, Mods = []
            }, new ScorePreviewText([new ScorePreviewTextRun(bottomText, "#FFFFFF", 0)]));
            return Convert.ToHexString(picture.ToArray());
        }
    }

    private sealed class FakeGoogle : HttpMessageHandler
    {
        public bool RefuseToken { get; init; }
        public List<string> Requests { get; } = [];
        public string? Metadata { get; private set; }
        public long UploadedBytes { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add($"{request.Method} {request.RequestUri!.Host}{request.RequestUri.AbsolutePath}");
            string path = request.RequestUri.AbsolutePath;
            if (path == "/token")
            {
                return RefuseToken
                    ? Json(HttpStatusCode.BadRequest,
                        """{"error":"invalid_grant","error_description":"Token has been expired or revoked."}""")
                    : Json(HttpStatusCode.OK, """{"access_token":"token","expires_in":3599}""");
            }

            Assert.Equal("Bearer token", request.Headers.Authorization?.ToString());
            if (path.EndsWith("/videos"))
            {
                Metadata = await request.Content!.ReadAsStringAsync(cancellationToken);
                HttpResponseMessage session = Json(HttpStatusCode.OK, "");
                session.Headers.Location = new Uri("https://upload.example/session");
                return session;
            }

            if (path == "/session")
            {
                UploadedBytes = (await request.Content!.ReadAsByteArrayAsync(cancellationToken)).Length;
                return Json(HttpStatusCode.OK, """{"id":"abc123"}""");
            }

            return Json(HttpStatusCode.OK, "{}");
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
            new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}
