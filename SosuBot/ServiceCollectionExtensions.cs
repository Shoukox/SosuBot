using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly;

using SosuBot.Monitoring;
using SosuBot.Shared.Http;

namespace SosuBot;

public static class ServiceCollectionExtensions
{
    public static IHttpClientBuilder AddCustomHttpClient(
        this IServiceCollection services,
        string name,
        int executionsPerMinute,
        TimeSpan? timeout = null,
        int? executionsPerSecond = null,
        Func<ILogger, IAsyncPolicy<HttpResponseMessage>>? retryPolicy = null,
        TimeSpan? connectTimeout = null)
    {
        IHttpClientBuilder builder = services.AddHttpClient(name);

        // Keep retries outside the rate limiter so every retry is rate-limited.
        if (retryPolicy is not null)
        {
            // One policy per client, created once its logger is available.
            IAsyncPolicy<HttpResponseMessage>? policy = null;
            builder.AddPolicyHandler((provider, _) => policy ??= retryPolicy(
                provider.GetRequiredService<ILoggerFactory>().CreateLogger($"SosuBot.Http.{name}")));
        }

        if (connectTimeout is { } configuredConnectTimeout)
        {
            if (configuredConnectTimeout <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(connectTimeout));

            builder.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                ConnectTimeout = configuredConnectTimeout
            });
        }

        return builder
            .ConfigureHttpClient(client =>
            {
                client.Timeout = timeout ?? TimeSpan.FromSeconds(120);
            })
            .AddHttpMessageHandler(sp => new OutboundHttpMetricsHandler(
                sp.GetRequiredService<BotMetrics>(),
                name))
            .AddHttpMessageHandler(sp => new RateLimitingHandler(
                sp.GetRequiredService<ILogger<RateLimitingHandler>>(),
                executionsPerMinute,
                executionsPerSecond));
    }
}
