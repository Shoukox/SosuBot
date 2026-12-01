using SosuBot.Localization;
using Telegram.Bot;

namespace SosuBot.TelegramHandlers.Abstract;

public interface ICommandContext<TUpdateType> where TUpdateType : class
{
    /// <summary>For what <see cref="Reply" /> does not cover: other chats, files, admin checks, rich messages.</summary>
    public ITelegramBotClient BotClient { get; }

    public TUpdateType Update { get; }

    /// <summary>Where the command answers.</summary>
    public ICommandReply Reply { get; }

    /// <summary>The chat's language, read again on every use, so a language change shows at once.</summary>
    public ILocalization Language { get; }

    public CancellationToken CancellationToken { get; }
}
