using System.Globalization;

namespace SosuBot.Services.Synchronization;

/// <summary>Whether a user may run one more command under a policy; every check spends a token.</summary>
public interface ICommandRateLimits
{
    Task<bool> IsAllowedAsync(RateLimiterFactory.RateLimitPolicy policy, long key);
}

/// <summary>The limits in Redis.</summary>
public sealed class RedisCommandRateLimits(RateLimiterFactory rateLimiterFactory) : ICommandRateLimits
{
    public Task<bool> IsAllowedAsync(RateLimiterFactory.RateLimitPolicy policy, long key) =>
        rateLimiterFactory.Get(policy).IsAllowedAsync(key.ToString(CultureInfo.InvariantCulture));
}
