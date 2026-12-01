using System.Globalization;
using System.Text;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SosuBot.Services.Ai;

/// <summary>What the speaker's osu! account in the bot is: their nick and saved mode.</summary>
public readonly record struct AiOsuAccount(string Username, Playmode Mode);

/// <summary>
///     Everything known when one message is answered: the message, what the chat said before it (as kept by
///     <see cref="AiChatMemory" />) and the osu! accounts of the people in it.
/// </summary>
/// <param name="Prompt">What the speaker said to the AI (the message text without the command or mention).</param>
/// <param name="StoredHistory">The chat's remembered messages, oldest first (<see cref="AiChatMemory.GetRecent" />).</param>
/// <param name="IsAssistantMessage">Whether a message of this chat was written by the AI.</param>
/// <param name="BotLanguage">The two-letter language of the bot in this chat.</param>
public sealed record AiConversationInput(
    Message Message,
    string Prompt,
    IReadOnlyList<AiChatMessage> StoredHistory,
    IReadOnlyDictionary<long, AiOsuAccount> OsuAccounts,
    long BotId,
    Func<int, bool> IsAssistantMessage,
    string BotLanguage,
    DateTime NowUtc);

/// <summary>
///     Builds what the model is given to answer one message: the situation (time, chat, who speaks and what exactly
///     they answer, with its full text and links) and the chat's history. Pure, so it is tested without Telegram.
/// </summary>
public static class AiConversation
{
    /// <summary>
    ///     How many earlier messages of the speaker (and her answers to them) are added beyond the chat's last
    ///     <see cref="AiChatMemory.MessagesPerChat" />, so a busy chat does not make her forget the conversation.
    /// </summary>
    public const int MaxEarlierSpeakerMessages = 10;

    /// <summary>The Telegram users whose osu! accounts the context mentions.</summary>
    public static IReadOnlySet<long> People(Message message, IReadOnlyList<AiChatMessage> history)
    {
        HashSet<long> people = history.Where(m => m.AuthorId is not null).Select(m => m.AuthorId!.Value).ToHashSet();
        if (message.From is { } speaker)
            people.Add(speaker.Id);
        if (message.ReplyToMessage?.From is { } replyAuthor)
            people.Add(replyAuthor.Id);
        return people;
    }

    /// <summary>
    ///     The history the model sees: the chat's last messages, and before them earlier messages of the speaker and
    ///     her answers to them.
    /// </summary>
    public static IReadOnlyList<AiChatMessage> SelectHistory(IReadOnlyList<AiChatMessage> stored, int currentMessageId,
        long speakerId)
    {
        List<AiChatMessage> others = stored.Where(m => m.MessageId != currentMessageId).ToList();
        int recentStart = Math.Max(0, others.Count - (AiChatMemory.MessagesPerChat - 1));
        IEnumerable<AiChatMessage> earlier = others.Take(recentStart)
            .Where(m => m.AuthorId == speakerId || (m.FromAssistant && m.ReplyToAuthorId == speakerId))
            .TakeLast(MaxEarlierSpeakerMessages);
        return [.. earlier, .. others.Skip(recentStart)];
    }

    public static AiReplyRequest Build(AiConversationInput input)
    {
        Message message = input.Message;
        User speaker = message.From!;
        IReadOnlyList<AiChatMessage> history = SelectHistory(input.StoredHistory, message.MessageId, speaker.Id);
        DateTime now = input.NowUtc;

        var context = new StringBuilder();
        context.AppendLine(CultureInfo.InvariantCulture,
            $"Сейчас {now:dd.MM.yyyy HH:mm} UTC ({now.AddHours(5):HH:mm} по Ташкенту).");
        context.AppendLine(message.Chat.Type == ChatType.Private
            ? $"Это личка с {AiChatMemory.DisplayName(speaker)}."
            : $"Это групповой чат «{message.Chat.Title}». Ниже последние сообщения чата, они просто для контекста.");
        context.AppendLine(CultureInfo.InvariantCulture,
            $"Язык бота в этом чате: {input.BotLanguage}. Отвечай на языке собеседника, а если его по сообщению не понять (например, позвали без текста), то на языке бота.");
        context.Append($"Тебе пишет {Describe(speaker, input.OsuAccounts)}");
        context.AppendLine(input.OsuAccounts.ContainsKey(speaker.Id)
            ? "."
            : ". Свой osu! аккаунт в боте не привязал (это делается командой /set ник).");
        DescribeWhatIsAnswered(context, input);

        List<AiTurn> turns = history
            .Select(m => new AiTurn(m.FromAssistant,
                m.FromAssistant ? m.Text : FormatChatMessage(m, input.OsuAccounts, now)))
            .ToList();
        string current = $"{Describe(speaker, input.OsuAccounts)}: " +
                         (string.IsNullOrWhiteSpace(input.Prompt) ? "(позвали тебя без текста)" : input.Prompt);

        return new AiReplyRequest(context.ToString().Trim(), turns, current, speaker.Id);
    }

    /// <summary>The message the speaker answers, whole: its author, text and links, the quoted part, its own reply.</summary>
    private static void DescribeWhatIsAnswered(StringBuilder context, AiConversationInput input)
    {
        Message message = input.Message;
        string? quote = message.Quote?.Text;
        if (message.ReplyToMessage is { } replied)
        {
            string author = input.IsAssistantMessage(replied.MessageId) ? "тебя"
                : replied.From?.Id == input.BotId ? "бота (это вывод какой-то команды бота)"
                : replied.From is { } from ? Describe(from, input.OsuAccounts)
                : "кого-то";
            string text = AiChatMemory.Shorten(AiChatMemory.DescribeContent(replied) ?? "[сообщение без текста]",
                AiChatMemory.MaxRepliedTextLength);
            if (AiChatMemory.ForwardedFrom(replied) is { } origin)
                context.AppendLine(CultureInfo.InvariantCulture,
                    $"Он(а) отвечает на пересланное сообщение: его переслал(а) {author}, а написал(а) изначально {origin}. Текст: «{text}».");
            else
                context.AppendLine(CultureInfo.InvariantCulture, $"Он(а) отвечает на сообщение {author}: «{text}».");

            if (quote is not null)
                context.AppendLine(CultureInfo.InvariantCulture, $"Из него процитировал(а) кусок: «{quote}».");

            // Telegram does not say what the replied message answered itself; the chat's memory may know.
            if (input.StoredHistory.LastOrDefault(m => m.MessageId == replied.MessageId && !m.FromAssistant) is
                { ReplyToText: { } earlierText } remembered)
                context.AppendLine(CultureInfo.InvariantCulture,
                    $"А то сообщение само было ответом на это (автор {remembered.ReplyToAuthorName ?? "неизвестен"}): «{earlierText}».");
        }
        else if (message.ExternalReply is { } external)
        {
            string origin = AiChatMemory.Origin(external.Origin) ?? "кого-то";
            string where = external.Chat?.Title is { } title ? $" из «{title}»" : " из другого чата";
            context.AppendLine(quote is null
                ? $"Он(а) отвечает на сообщение {origin}{where}, его текста не видно."
                : $"Он(а) отвечает на сообщение {origin}{where}, процитировав: «{quote}».");
        }
    }

    private static string FormatChatMessage(AiChatMessage message, IReadOnlyDictionary<long, AiOsuAccount> osuAccounts,
        DateTime now)
    {
        var text = new StringBuilder(message.AuthorName);
        if (message.AuthorUsername is { } username)
            text.Append(" (@").Append(username).Append(')');
        if (message.AuthorId is { } id && osuAccounts.TryGetValue(id, out AiOsuAccount osu))
            text.Append(" [osu: ").Append(osu.Username).Append(']');
        int minutes = (int)(now - message.SentAtUtc).TotalMinutes;
        if (minutes >= 2)
            text.Append(" | ").Append(minutes < 120 ? $"{minutes} мин назад" : $"{minutes / 60} ч назад");
        text.Append(": ").Append(message.Text);
        if (message.ReplyToAuthorName is { } replyAuthor)
            text.Append(" (в ответ ").Append(replyAuthor)
                .Append(message.ReplyToText is { } quoted ? $": «{quoted}»" : "").Append(')');
        return text.ToString();
    }

    private static string Describe(User user, IReadOnlyDictionary<long, AiOsuAccount> osuAccounts)
    {
        var text = new StringBuilder(AiChatMemory.DisplayName(user));
        if (user.Username is { } username)
            text.Append(" (@").Append(username).Append(')');
        if (osuAccounts.TryGetValue(user.Id, out AiOsuAccount osu))
            text.Append(", ник в osu!: ").Append(osu.Username).Append(", основной режим ").Append(osu.Mode.ToGamemode());
        return text.ToString();
    }
}
