using Telegram.Bot.Exceptions;

namespace SosuBot.Extensions;

public static class TelegramErrorExtensions
{
    /// <summary>
    /// Telegram refused to edit a message into exactly what it already shows (400 «message is not modified»), as after
    /// two quick clicks on the same button. Nothing went wrong: the user already sees the answer.
    /// </summary>
    public static bool IsMessageNotModified(this ApiRequestException exception) =>
        exception.Message.Contains("message is not modified", StringComparison.OrdinalIgnoreCase);
}
