using System.Text.RegularExpressions;
using Telegram.Bot.Types;

namespace SosuBot.Services.Ai;

/// <summary>
/// Decides whether an ordinary (non-command) message is addressed to the AI: it mentions the bot's @username, in
/// groups and private chats alike. Access is checked separately.
/// </summary>
public static class AiTriggers
{
    /// <returns>The text to answer, or <c>null</c> when the message is not for the AI.</returns>
    public static string? Detect(Message message, string botUsername)
    {
        // Hidden links stay visible to the AI as addresses after their words.
        string? text = AiChatMemory.TextWithLinks(message);
        if (string.IsNullOrWhiteSpace(text) || message.ForwardOrigin is not null || message.From?.IsBot == true)
            return null;

        string mention = "@" + botUsername;
        return text.Contains(mention, StringComparison.OrdinalIgnoreCase)
            ? Regex.Replace(text, Regex.Escape(mention), "", RegexOptions.IgnoreCase).Trim()
            : null;
    }
}
