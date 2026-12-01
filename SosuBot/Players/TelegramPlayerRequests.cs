using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SosuBot.Players;

/// <summary>Builds <see cref="PlayerRequest" />s from Telegram messages and words lookup failures.</summary>
public static class TelegramPlayerRequests
{
    /// <param name="message">The command message.</param>
    /// <param name="playerText">The player part of the arguments, with the mode and everything else removed.</param>
    /// <param name="mode">The mode given in the arguments.</param>
    /// <param name="numberIsId">Whether a bare number is an osu! user id.</param>
    /// <param name="replyPicksPlayer">
    ///     Whether replying to a message picks its author's linked player. <c>false</c> where the reply already means
    ///     something else, like the beatmap in <c>/score</c>.
    /// </param>
    public static PlayerRequest ToPlayerRequest(
        this Message message,
        string? playerText,
        Playmode? mode,
        bool numberIsId = false,
        bool replyPicksPlayer = true)
    {
        PlayerTarget? target = MentionedUser(message, playerText) ?? PlayerTarget.Parse(playerText, numberIsId);
        return new PlayerRequest(target, mode, message.From!.Id,
            replyPicksPlayer ? ReplyAuthor(message)?.Id : null);
    }

    /// <summary>The author of the replied message, if the command really replies to someone.</summary>
    public static User? ReplyAuthor(Message message)
    {
        Message? replied = message.ReplyToMessage;
        // In forum topics a message without a reply still "replies" to the topic's service message.
        if (replied?.From is not { } author || replied.ForumTopicCreated is not null)
            return null;

        return author;
    }

    /// <summary>Users mentioned without a username: Telegram sends their id with the message.</summary>
    public static IEnumerable<(User User, string Text)> TextMentions(Message message)
    {
        if (message.Text is null || message.Entities is null)
            yield break;

        foreach (MessageEntity entity in message.Entities)
        {
            if (entity.Type != MessageEntityType.TextMention || entity.User is null || entity.Offset < 0 ||
                entity.Length <= 0 || entity.Offset + entity.Length > message.Text.Length)
                continue;

            yield return (entity.User, message.Text.Substring(entity.Offset, entity.Length).Trim());
        }
    }

    /// <summary>The text for a lookup that found nobody.</summary>
    /// <param name="usage">The command's own hint, shown when the arguments name nobody.</param>
    public static string ErrorText(this PlayerLookupResult result, ILocalization language, string usage)
    {
        string query = (result.Query ?? string.Empty).EncodeHtml()!;
        return result.Outcome switch
        {
            PlayerLookupOutcome.NeedName => usage,
            PlayerLookupOutcome.NotFound when query.Contains(' ') =>
                LocalizationMessageHelper.ErrorSpecificUserNotFound(language, query) + "\n\n" +
                language.error_hintReplaceSpaces,
            PlayerLookupOutcome.NotFound => LocalizationMessageHelper.ErrorSpecificUserNotFound(language, query),
            PlayerLookupOutcome.MentionNotLinked => language.error_mentionNotLinked.Fill([query]),
            _ => language.error_userNotFound
        };
    }

    private static PlayerTarget.TelegramUser? MentionedUser(Message message, string? playerText)
    {
        string text = playerText?.Trim() ?? string.Empty;
        if (text.Length == 0)
            return null;

        foreach ((User user, string mentionText) in TextMentions(message))
        {
            if (string.Equals(mentionText, text, StringComparison.OrdinalIgnoreCase))
                return new PlayerTarget.TelegramUser(user.Id, mentionText);
        }

        return null;
    }
}
