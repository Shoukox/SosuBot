using SosuBot.Localization;
using Telegram.Bot;

namespace SosuBot.TelegramHandlers.Abstract;

public class CommandContext<TUpdateType>(
    ITelegramBotClient botClient,
    TUpdateType update,
    ICommandReply reply,
    Func<ILocalization> language,
    CancellationToken cancellationToken) : ICommandContext<TUpdateType>
    where TUpdateType : class
{
    public ITelegramBotClient BotClient { get; } = botClient;
    public TUpdateType Update { get; } = update;
    public ICommandReply Reply { get; } = reply;
    public ILocalization Language => language();
    public CancellationToken CancellationToken { get; } = cancellationToken;
}
