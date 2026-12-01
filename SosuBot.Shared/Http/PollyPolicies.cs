using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Contrib.WaitAndRetry;

namespace SosuBot.Shared.Http;

/// <summary>
/// How the bot and the observer retry HTTP requests: transient failures (no answer, 408, 429, 5xx) with jittered
/// backoff, and 429 again after the server's Retry-After.
/// </summary>
public static class PollyPolicies
{
    private static readonly TimeSpan[] TelegramRetryDelays =
    [
        TimeSpan.Zero,
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromSeconds(1.5)
    ];

    /// <summary>For osu! and other sites.</summary>
    public static IAsyncPolicy<HttpResponseMessage> GetCombinedPolicy(ILogger logger) => Policy.WrapAsync(
        CreateTransientRetryPolicy(Backoff.DecorrelatedJitterBackoffV2(TimeSpan.FromSeconds(1), 3), logger),
        GetRetryAfterPolicy(logger));

    /// <summary>For Telegram: quick retries, and a timed-out request is retried too.</summary>
    public static IAsyncPolicy<HttpResponseMessage> GetTelegramPolicy(ILogger logger) => Policy.WrapAsync(
        CreateTransientRetryPolicy(TelegramRetryDelays, logger, handleTimeoutCancellation: true),
        GetRetryAfterPolicy(logger));

    private static IAsyncPolicy<HttpResponseMessage> CreateTransientRetryPolicy(
        IEnumerable<TimeSpan> retryDelays,
        ILogger logger,
        bool handleTimeoutCancellation = false)
    {
        PolicyBuilder<HttpResponseMessage> policy = Policy<HttpResponseMessage>
            .Handle<HttpRequestException>(IsTransientHttpRequestException)
            .OrResult(response =>
                response.StatusCode == HttpStatusCode.RequestTimeout ||
                (int)response.StatusCode >= 500)
            .Or<TaskCanceledException>(exception =>
                handleTimeoutCancellation &&
                (exception.InnerException is TimeoutException ||
                 !exception.CancellationToken.IsCancellationRequested))
            .Or<TimeoutException>(_ => handleTimeoutCancellation);

        return policy.WaitAndRetryAsync(
            retryDelays,
            onRetry: (outcome, delay, attempt, _) =>
            {
                if (outcome.Exception != null)
                    logger.LogWarning(outcome.Exception,
                        "Transient exception (attempt {Attempt}). Waiting {Delay} before retry", attempt, delay);
                else if (outcome.Result != null)
                    logger.LogWarning(
                        "Transient HTTP response (attempt {Attempt}). StatusCode: {StatusCode}. Waiting {Delay} before retry. ReasonPhrase: {Reason}",
                        attempt, (int)outcome.Result.StatusCode, delay, outcome.Result.ReasonPhrase);
                else
                    logger.LogWarning("Transient error (attempt {Attempt}). Waiting {Delay} before retry", attempt, delay);
            });
    }

    private static bool IsTransientHttpRequestException(HttpRequestException exception)
    {
        if (TryGetStatusCode(exception, out HttpStatusCode statusCode))
        {
            return statusCode == HttpStatusCode.RequestTimeout ||
                   statusCode == HttpStatusCode.TooManyRequests ||
                   (int)statusCode >= 500;
        }

        // Exceptions without an HTTP status code are normally transport failures (DNS, connection reset, timeout).
        return true;
    }

    private static bool TryGetStatusCode(HttpRequestException exception, out HttpStatusCode statusCode)
    {
        if (exception.StatusCode is { } exceptionStatusCode)
        {
            statusCode = exceptionStatusCode;
            return true;
        }

        // OsuApi.Core 0.1.0 puts the status code only in the exception text.
        const string marker = "status code ";
        int markerIndex = exception.Message.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        int statusCodeStart = markerIndex + marker.Length;
        if (markerIndex >= 0 &&
            statusCodeStart + 3 <= exception.Message.Length &&
            int.TryParse(exception.Message.AsSpan(statusCodeStart, 3), out int numericStatusCode) &&
            Enum.IsDefined(typeof(HttpStatusCode), numericStatusCode))
        {
            statusCode = (HttpStatusCode)numericStatusCode;
            return true;
        }

        statusCode = default;
        return false;
    }

    private static IAsyncPolicy<HttpResponseMessage> GetRetryAfterPolicy(ILogger logger) => Policy
        .HandleResult<HttpResponseMessage>(r => r.StatusCode == HttpStatusCode.TooManyRequests)
        .WaitAndRetryAsync(
            3,
            (_, response, _) =>
            {
                RetryConditionHeaderValue? retryAfter = response.Result.Headers.RetryAfter;
                if (retryAfter == null) return TimeSpan.FromSeconds(5);
                if (retryAfter.Delta.HasValue) return retryAfter.Delta.Value;
                if (retryAfter.Date.HasValue)
                {
                    TimeSpan delta = retryAfter.Date.Value - DateTimeOffset.UtcNow;
                    return delta > TimeSpan.Zero ? delta : TimeSpan.FromSeconds(1);
                }

                logger.LogWarning("Retry-After header is present but has no Delta or Date. Using default delay");
                return TimeSpan.FromSeconds(10);
            },
            (_, delay, retryCount, _) =>
            {
                logger.LogWarning("Received 429. Retrying after {Delay} (retry {Retry})", delay, retryCount);
                return Task.CompletedTask;
            });
}
