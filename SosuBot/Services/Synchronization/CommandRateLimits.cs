using System.Globalization;

namespace SosuBot.Services.Synchronization;

/// <summary>Whether a user may run one more command under a policy; every check spends a token.</summary>
public interface ICommandRateLimits
{
    /// <param name="cost">How many uses this one counts as.</param>
    Task<bool> IsAllowedAsync(RateLimiterFactory.RateLimitPolicy policy, long key, int cost = 1);
}

/// <summary>The limits in Redis.</summary>
public sealed class RedisCommandRateLimits(RateLimiterFactory rateLimiterFactory) : ICommandRateLimits
{
    public Task<bool> IsAllowedAsync(RateLimiterFactory.RateLimitPolicy policy, long key, int cost = 1) =>
        rateLimiterFactory.Get(policy).IsAllowedAsync(key.ToString(CultureInfo.InvariantCulture), cost);
}
