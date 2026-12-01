using SosuBot.Localization;
using SosuBot.Services.Synchronization;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Abstract;

/// <summary>
///     What every command shares before its own logic: the rate limit it declares. A refused command gets the policy's
///     text as its reply, a refused button gets it as the answer to the press.
/// </summary>
public sealed class CommandPipeline(ICommandRateLimits rateLimits)
{
    public async Task RunAsync(CommandBase<Message> command, ICommandContext<Message> context)
    {
        command.SetContext(context);
        if (await RefusedPolicyAsync(command, context.Update.From?.Id ?? context.Update.Chat.Id) is { } policy)
        {
            await context.Reply.SendAsync(RefusalText(policy, context.Language));
            return;
        }

        await command.ExecuteAsync();
    }

    public async Task RunAsync(CommandBase<CallbackQuery> command, ICommandContext<CallbackQuery> context)
    {
        command.SetContext(context);
        if (await RefusedPolicyAsync(command, context.Update.From.Id) is { } policy)
        {
            await context.Reply.AnswerAsync(RefusalText(policy, context.Language));
            return;
        }

        await command.ExecuteAsync();
    }

    /// <summary>What a user over the limit is told.</summary>
    public static string RefusalText(RateLimiterFactory.RateLimitPolicy policy, ILocalization language) =>
        policy == RateLimiterFactory.RateLimitPolicy.RenderCommand
            ? language.replayRender_rateLimit
            : language.common_rateLimitSlowDown;

    private async Task<RateLimiterFactory.RateLimitPolicy?> RefusedPolicyAsync<T>(CommandBase<T> command, long key)
        where T : class
    {
        if (command.RateLimit is not { } policy)
            return null;

        return await rateLimits.IsAllowedAsync(policy, key, await command.GetRateLimitCostAsync()) ? null : policy;
    }
}
