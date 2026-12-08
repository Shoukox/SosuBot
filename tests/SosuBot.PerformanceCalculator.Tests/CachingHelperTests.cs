using System.Net;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Helpers;
using SosuBot.Services;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>Images of beatmaps and players are downloaded once; a failed download is tried again.</summary>
public sealed class CachingHelperTests
{
    [Fact]
    public async Task ACoverIsDownloadedOnce()
    {
        var osu = new FakeOsu();
        CachingHelper cache = Create(osu);

        byte[]? first = await cache.GetOrCacheBeatmapCover(1);
        byte[]? second = await cache.GetOrCacheBeatmapCover(1);

        Assert.Equal(first, second);
        Assert.Equal(["/beatmaps/1/covers/cover@2x.jpg"], osu.Requests);
    }

    [Fact]
    public async Task AMissingImageIsNotCached()
    {
        var osu = new FakeOsu { Missing = true };
        CachingHelper cache = Create(osu);
        var user = new User { AvatarUrl = "https://a.ppy.sh/2?1.jpeg" };

        Assert.Null(await cache.GetOrCacheAvatar(user));
        osu.Missing = false;

        Assert.NotNull(await cache.GetOrCacheAvatar(user));
        Assert.Equal(2, osu.Requests.Count);
    }

    [Fact]
    public async Task APlayerWithoutAnAvatarAsksForNothing()
    {
        var osu = new FakeOsu();

        Assert.Null(await Create(osu).GetOrCacheAvatar(new User()));
        Assert.Empty(osu.Requests);
    }

    private static CachingHelper Create(FakeOsu osu)
    {
        HybridCache hybridCache = new ServiceCollection().AddHybridCache().Services.BuildServiceProvider()
            .GetRequiredService<HybridCache>();
        var images = new OsuProfileImageService(new Factory(osu), NullLogger<OsuProfileImageService>.Instance);
        return new CachingHelper(hybridCache, images, NullLogger<CachingHelper>.Instance);
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class FakeOsu : HttpMessageHandler
    {
        public bool Missing { get; set; }
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            lock (Requests)
                Requests.Add(request.RequestUri!.AbsolutePath);
            return Task.FromResult(Missing
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) });
        }
    }
}
