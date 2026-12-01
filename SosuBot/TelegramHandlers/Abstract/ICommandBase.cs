using SosuBot.Services.Synchronization;

namespace SosuBot.TelegramHandlers.Abstract;

public interface ICommandBase<TUpdateType> where TUpdateType : class
{
    public RateLimiterFactory.RateLimitPolicy? RateLimit { get; }
    public void SetContext(ICommandContext<TUpdateType> context);
    public Task ExecuteAsync();
}
