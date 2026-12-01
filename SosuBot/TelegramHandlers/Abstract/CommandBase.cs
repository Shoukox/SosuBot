using SosuBot.Services.Synchronization;

namespace SosuBot.TelegramHandlers.Abstract;

/// <summary>
///     A command gets its services through the constructor (it is created from the update's scope) and declares its
///     <see cref="RateLimit" />; <see cref="CommandPipeline" /> checks the limit and then runs it.
/// </summary>
public abstract class CommandBase<TUpdateType> : ICommandBase<TUpdateType> where TUpdateType : class
{
    /// <summary>
    ///     Use <see cref="SetContext(ICommandContext{TUpdateType})" /> before calling <see cref="ExecuteAsync()" />!
    /// </summary>
    protected ICommandContext<TUpdateType> Context { get; private set; } = null!;

    /// <summary>The limit the pipeline checks before the command runs; without one the command is not limited.</summary>
    public virtual RateLimiterFactory.RateLimitPolicy? RateLimit => null;

    /// <summary>How many uses of <see cref="RateLimit" /> this call counts as; the context is already set.</summary>
    public virtual Task<int> GetRateLimitCostAsync() => Task.FromResult(1);

    public void SetContext(ICommandContext<TUpdateType> context)
    {
        Context = context;
    }

    public abstract Task ExecuteAsync();
}
