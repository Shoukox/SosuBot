using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SosuBot.Services.Ai;

/// <summary>One remembered chat message, already reduced to what the AI needs.</summary>
public sealed record AiChatMessage(
    int MessageId,
    long? AuthorId,
    string AuthorName,
    string? AuthorUsername,
    bool FromAssistant,
    string Text,
    DateTime SentAtUtc,
    string? ReplyToAuthorName,
    string? ReplyToText,
    long? ReplyToAuthorId = null);

/// <summary>
/// The last messages of every chat the bot sees, so the AI understands what people were talking about.
/// Lives in memory only and is bounded: <see cref="StoredMessagesPerChat" /> messages per chat, at most
/// <see cref="MaxChats" /> chats, and chats silent for <see cref="ChatIdleTimeout" /> are forgotten.
/// The AI sees the last <see cref="MessagesPerChat" /> of them, plus older ones of the person it answers.
/// </summary>
public sealed partial class AiChatMemory
{
    /// <summary>How many of the chat's last messages the AI sees.</summary>
    public const int MessagesPerChat = 20;

    /// <summary>
    ///     How many messages a chat keeps: more than the AI sees, so a busy chat does not push out what the person it
    ///     answers said to her a little earlier.
    /// </summary>
    public const int StoredMessagesPerChat = 40;

    /// <summary>How many of her own message ids a chat keeps, so a reply to an old answer is still known as hers.</summary>
    public const int AssistantMessageIdsPerChat = 200;

    /// <summary>The longest replied-to message the AI is shown (a command's output can be long).</summary>
    public const int MaxRepliedTextLength = 3_000;
    public const int MaxChats = 2_000;
    public const int MaxTextLength = 700;
    public static readonly TimeSpan ChatIdleTimeout = TimeSpan.FromHours(24);

    private readonly ConcurrentDictionary<long, ChatLog> _chats = new();
    private readonly TimeProvider _time;
    private int _trimming;

    public AiChatMemory() : this(TimeProvider.System)
    {
    }

    public AiChatMemory(TimeProvider time) => _time = time;

    public int ChatCount => _chats.Count;

    /// <summary>Remembers a message somebody sent to a chat. Admin commands other than /c ai are skipped.</summary>
    /// <remarks>/ai and /c ai are remembered as the question alone.</remarks>
    public void Remember(Message message)
    {
        if (message.From is null)
            return;

        string? text = Describe(message);
        if (text is null)
            return;

        Add(message.Chat.Id, new AiChatMessage(
            message.MessageId,
            message.From.Id,
            DisplayName(message.From),
            message.From.Username,
            FromAssistant: false,
            Shorten(text),
            message.Date.Kind == DateTimeKind.Utc ? message.Date : message.Date.ToUniversalTime(),
            message.ReplyToMessage?.From is { } replyAuthor ? DisplayName(replyAuthor) : null,
            message.ReplyToMessage is { } reply ? Describe(reply) is { } replyText ? Shorten(replyText, 300) : null : null,
            message.ReplyToMessage?.From?.Id));
    }

    /// <summary>Remembers a message the AI sent, so it knows what it already said.</summary>
    /// <param name="replyToAuthorId">Whom she answered, so her answers stay with that person's older messages.</param>
    public void RememberAssistant(long chatId, int messageId, string text, string? replyToAuthorName,
        string? replyToText, long? replyToAuthorId = null)
    {
        Add(chatId, new AiChatMessage(messageId, null, "", null, FromAssistant: true, Shorten(text),
            _time.GetUtcNow().UtcDateTime, replyToAuthorName,
            replyToText is null ? null : Shorten(replyToText, 300), replyToAuthorId));
    }

    public bool IsAssistantMessage(long chatId, int messageId) =>
        _chats.TryGetValue(chatId, out ChatLog? log) && log.IsAssistantMessage(messageId);

    /// <summary>The chat's remembered messages, oldest first.</summary>
    public IReadOnlyList<AiChatMessage> GetRecent(long chatId) =>
        _chats.TryGetValue(chatId, out ChatLog? log) ? log.Snapshot() : [];

    /// <summary>
    /// Text that stands for a message: its text or caption, or a short note about the media. <c>null</c> for
    /// messages the AI should not see.
    /// </summary>
    public static string? Describe(Message message)
    {
        string? described = DescribeContent(message);
        return described is null || ForwardedFrom(message) is not { } origin
            ? described
            : $"[переслано от {origin}] {described}";
    }

    /// <summary>
    ///     The message's text or caption with the addresses of its hidden links (a word that links somewhere, as in
    ///     the bot's own command output) written after them, so links are not lost.
    /// </summary>
    public static string? TextWithLinks(Message message)
    {
        string? text = message.Text ?? message.Caption;
        MessageEntity[]? entities = message.Text is not null ? message.Entities : message.CaptionEntities;
        if (text is null || entities is null)
            return text;

        var withLinks = new System.Text.StringBuilder(text);
        foreach (MessageEntity entity in entities
                     .Where(e => e is { Type: MessageEntityType.TextLink, Url: not null })
                     .OrderByDescending(e => e.Offset))
        {
            int end = entity.Offset + entity.Length;
            if (entity.Offset < 0 || end > text.Length)
                continue;
            string label = text.Substring(entity.Offset, entity.Length).Trim();
            if (!string.Equals(label, entity.Url, StringComparison.OrdinalIgnoreCase))
                withLinks.Insert(end, $" ({entity.Url})");
        }

        return withLinks.ToString();
    }

    /// <summary>Who wrote a forwarded message originally; <c>null</c> for a message that was not forwarded.</summary>
    public static string? ForwardedFrom(Message message) => Origin(message.ForwardOrigin);

    public static string? Origin(MessageOrigin? origin) => origin switch
    {
        MessageOriginUser { SenderUser: var user } when user.IsBot => $"бота {DisplayName(user)}",
        MessageOriginUser { SenderUser: var user } => user.Username is { } username
            ? $"{DisplayName(user)} (@{username})"
            : DisplayName(user),
        MessageOriginHiddenUser hidden => hidden.SenderUserName,
        MessageOriginChat chat => $"чата «{chat.SenderChat.Title}»",
        MessageOriginChannel channel => $"канала «{channel.Chat.Title}»",
        null => null,
        _ => "кого-то"
    };

    /// <summary>What <see cref="Describe" /> says about the message itself, without where it was forwarded from.</summary>
    public static string? DescribeContent(Message message)
    {
        string? text = TextWithLinks(message);
        if (text is not null)
        {
            // Of /ai and /c ai only what was asked of the AI is kept.
            Match ai = AiCommandPattern().Match(text);
            if (ai.Success)
                return ai.Groups["prompt"].Value.Trim() is { Length: > 0 } prompt ? prompt : "(позвали тебя)";

            // Other admin commands stay private.
            bool adminCommand = text.StartsWith("/c", StringComparison.OrdinalIgnoreCase) &&
                                (text.Length == 2 || char.IsWhiteSpace(text[2]) || text[2] == '@');
            return adminCommand ? null : text;
        }

        return message.Type switch
        {
            MessageType.Sticker => $"[стикер {message.Sticker?.Emoji}]".Replace(" ]", "]"),
            MessageType.Photo => "[фото]",
            MessageType.Video => "[видео]",
            MessageType.Animation => "[гифка]",
            MessageType.Voice => "[голосовое]",
            MessageType.VideoNote => "[кружок]",
            MessageType.Audio => "[аудио]",
            MessageType.Document => $"[файл {message.Document?.FileName}]".Replace(" ]", "]"),
            MessageType.Poll => $"[опрос: {message.Poll?.Question}]",
            _ => null
        };
    }

    /// <summary>"/ai text", "/c ai text" and their "@bot" forms: the text after "ai", line breaks included.</summary>
    public static string? ExtractAiCommandPrompt(string text)
    {
        Match match = AiCommandPattern().Match(text);
        return match.Success ? match.Groups["prompt"].Value.Trim() : null;
    }

    public static string DisplayName(User user)
    {
        string name = string.IsNullOrWhiteSpace(user.LastName) ? user.FirstName : $"{user.FirstName} {user.LastName}";
        return string.IsNullOrWhiteSpace(name) ? user.Username ?? "кто-то" : name.Trim();
    }

    private void Add(long chatId, AiChatMessage message)
    {
        ChatLog log = _chats.GetOrAdd(chatId, _ => new ChatLog());
        log.Add(message, _time.GetUtcNow());

        if (_chats.Count > MaxChats)
            ForgetQuietChats();
    }

    private void ForgetQuietChats()
    {
        if (Interlocked.Exchange(ref _trimming, 1) == 1)
            return;

        try
        {
            DateTimeOffset idleSince = _time.GetUtcNow() - ChatIdleTimeout;
            foreach ((long chatId, ChatLog log) in _chats)
            {
                if (log.LastActivity < idleSince)
                    _chats.TryRemove(chatId, out _);
            }

            int excess = _chats.Count - MaxChats / 10 * 9;
            if (excess <= 0)
                return;

            foreach (long chatId in _chats.OrderBy(pair => pair.Value.LastActivity).Take(excess).Select(pair => pair.Key)
                         .ToList())
                _chats.TryRemove(chatId, out _);
        }
        finally
        {
            Volatile.Write(ref _trimming, 0);
        }
    }

    public static string Shorten(string text, int maxLength = MaxTextLength)
    {
        text = text.Trim();
        return text.Length <= maxLength ? text : text[..maxLength] + "…";
    }

    [GeneratedRegex(@"^/(?:c(?:@\w+)?\s+ai|ai(?:@\w+)?)(?:\s+(?<prompt>[\s\S]*))?$", RegexOptions.IgnoreCase)]
    private static partial Regex AiCommandPattern();

    private sealed class ChatLog
    {
        private readonly Queue<AiChatMessage> _messages = new();
        private readonly HashSet<int> _assistantMessageIds = [];
        private readonly Queue<int> _assistantMessageOrder = new();
        private long _lastActivityTicks;

        public DateTimeOffset LastActivity => new(Interlocked.Read(ref _lastActivityTicks), TimeSpan.Zero);

        public void Add(AiChatMessage message, DateTimeOffset now)
        {
            lock (_messages)
            {
                _messages.Enqueue(message);
                while (_messages.Count > StoredMessagesPerChat)
                    _messages.Dequeue();

                if (message.FromAssistant && _assistantMessageIds.Add(message.MessageId))
                {
                    _assistantMessageOrder.Enqueue(message.MessageId);
                    while (_assistantMessageOrder.Count > AssistantMessageIdsPerChat)
                        _assistantMessageIds.Remove(_assistantMessageOrder.Dequeue());
                }
            }

            Interlocked.Exchange(ref _lastActivityTicks, now.UtcTicks);
        }

        public IReadOnlyList<AiChatMessage> Snapshot()
        {
            lock (_messages)
                return _messages.ToArray();
        }

        public bool IsAssistantMessage(int messageId)
        {
            lock (_messages)
                return _assistantMessageIds.Contains(messageId);
        }
    }
}
