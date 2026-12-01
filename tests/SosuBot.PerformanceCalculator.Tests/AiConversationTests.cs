using SosuBot.Database.Models;
using SosuBot.Services.Ai;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>
///     What Sonya is told when she answers a message: above all, the message the person replies to, whole, with its
///     links, its quoted part and where it was forwarded from.
/// </summary>
public sealed class AiConversationTests
{
    private const long ChatId = -100;
    private const long BotId = 999;
    private const long Speaker = 1;
    private static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    private readonly AiChatMemory _memory = new();

    private static readonly User SpeakerUser = new() { Id = Speaker, FirstName = "Шахзод", Username = "shoukko" };
    private static readonly User Friend = new() { Id = 2, FirstName = "Дима", Username = "dimaestro" };
    private static readonly User Bot = new() { Id = BotId, FirstName = "SosuBot", Username = "sosubot", IsBot = true };

    private static Message ChatMessage(int id, User from, string text, Message? reply = null,
        MessageEntity[]? entities = null) => new()
    {
        Id = id,
        Chat = new Chat { Id = ChatId, Type = ChatType.Supergroup, Title = "osu! чат" },
        From = from,
        Date = Now,
        Text = text,
        Entities = entities,
        ReplyToMessage = reply
    };

    /// <summary>The bot's /last output: the player's name and the map are words that link somewhere.</summary>
    private static Message LastOutput(int id) => ChatMessage(id, Bot, "mrekk (osu!std)\n1. Big Black [WHO'S AFRAID] 98%",
        entities:
        [
            new MessageEntity { Type = MessageEntityType.TextLink, Offset = 0, Length = 5, Url = "https://osu.ppy.sh/users/7562902" },
            new MessageEntity { Type = MessageEntityType.TextLink, Offset = 19, Length = 9, Url = "https://osu.ppy.sh/b/131891" }
        ]);

    private string ContextFor(Message message, string prompt) => Build(message, prompt).Context;

    private AiReplyRequest Build(Message message, string prompt) => AiConversation.Build(new AiConversationInput(
        message,
        prompt,
        _memory.GetRecent(ChatId),
        new Dictionary<long, AiOsuAccount> { [Speaker] = new("Shoukko", Playmode.Osu) },
        BotId,
        id => _memory.IsAssistantMessage(ChatId, id),
        "ru",
        Now));

    [Fact]
    public void HiddenLinksAreWrittenAfterTheirWords()
    {
        Assert.Equal("mrekk (https://osu.ppy.sh/users/7562902) (osu!std)\n1. Big Black (https://osu.ppy.sh/b/131891) [WHO'S AFRAID] 98%",
            AiChatMemory.TextWithLinks(LastOutput(1)));
    }

    [Fact]
    public void AReplyToACommandsOutputShowsItWholeWithItsLinks()
    {
        Message question = ChatMessage(11, SpeakerUser, "соня, норм скор?", reply: LastOutput(10));

        string context = ContextFor(question, "соня, норм скор?");

        Assert.Contains("отвечает на сообщение бота (это вывод какой-то команды бота)", context);
        Assert.Contains("https://osu.ppy.sh/users/7562902", context);
        Assert.Contains("Big Black (https://osu.ppy.sh/b/131891) [WHO'S AFRAID] 98%", context);
    }

    [Fact]
    public void AQuoteIsShownTogetherWithTheWholeMessage()
    {
        Message question = ChatMessage(11, SpeakerUser, "это сколько пп?", reply: LastOutput(10));
        question.Quote = new TextQuote { Text = "98%" };

        string context = ContextFor(question, "это сколько пп?");

        Assert.Contains("Big Black", context);
        Assert.Contains("процитировал(а) кусок: «98%»", context);
    }

    [Fact]
    public void AReplyToAForwardedMessageNamesItsAuthorAndKeepsItsLinks()
    {
        Message forwarded = LastOutput(10);
        forwarded.From = Friend;
        forwarded.ForwardOrigin = new MessageOriginUser { SenderUser = Bot, Date = Now };
        Message question = ChatMessage(11, SpeakerUser, "соня глянь", reply: forwarded);

        string context = ContextFor(question, "глянь");

        Assert.Contains("пересланное сообщение: его переслал(а) Дима (@dimaestro), а написал(а) изначально бота SosuBot", context);
        Assert.Contains("https://osu.ppy.sh/b/131891", context);
    }

    [Fact]
    public void AForwardedMessageIsRememberedWithItsAuthor()
    {
        Message forwarded = ChatMessage(5, Friend, "мой первый 8* пасс");
        forwarded.ForwardOrigin = new MessageOriginUser
            { SenderUser = new User { Id = 3, FirstName = "Ваня", Username = "vanya" }, Date = Now };

        _memory.Remember(forwarded);

        Assert.Equal("[переслано от Ваня (@vanya)] мой первый 8* пасс", _memory.GetRecent(ChatId)[0].Text);
    }

    [Fact]
    public void AReplyToHerOldAnswerIsStillHers()
    {
        _memory.RememberAssistant(ChatId, 3, "ну такое, 3 мисса на джампах", "Шахзод", "оцени", Speaker);
        for (var i = 100; i < 100 + AiChatMemory.StoredMessagesPerChat; i++)
            _memory.Remember(ChatMessage(i, Friend, "флуд"));
        Message question = ChatMessage(200, SpeakerUser, "а почему такое?",
            reply: ChatMessage(3, Bot, "ну такое, 3 мисса на джампах"));

        Assert.Contains("отвечает на сообщение тебя", ContextFor(question, "а почему такое?"));
    }

    [Fact]
    public void WhatTheRepliedMessageAnsweredComesFromTheChatsMemory()
    {
        Message original = ChatMessage(1, Friend, "зафкшил наконец");
        Message answer = ChatMessage(2, SpeakerUser, "красава", reply: original);
        _memory.Remember(original);
        _memory.Remember(answer);
        // Telegram does not repeat the reply inside a replied message.
        Message question = ChatMessage(3, Friend, "соня, а ты что скажешь?",
            reply: ChatMessage(2, SpeakerUser, "красава"));

        Assert.Contains("А то сообщение само было ответом на это (автор Дима): «зафкшил наконец»",
            ContextFor(question, "а ты что скажешь?"));
    }

    [Fact]
    public void TheSpeakersEarlierTalkWithHerSurvivesABusyChat()
    {
        _memory.Remember(ChatMessage(1, SpeakerUser, "соня, подбери мне карту на 6 звёзд"));
        _memory.RememberAssistant(ChatId, 2, "лови https://osu.ppy.sh/b/1", "Шахзод", "подбери", Speaker);
        for (var i = 10; i < 10 + AiChatMemory.MessagesPerChat; i++)
            _memory.Remember(ChatMessage(i, Friend, $"флуд {i}"));
        Message question = ChatMessage(100, SpeakerUser, "соня, а полегче?");

        AiReplyRequest request = Build(question, "а полегче?");

        Assert.Contains(request.History, turn => turn.Text.Contains("подбери мне карту на 6 звёзд"));
        Assert.Contains(request.History, turn => turn.FromAssistant && turn.Text == "лови https://osu.ppy.sh/b/1");
        Assert.DoesNotContain(request.History, turn => turn.Text.EndsWith("флуд 10"));
        Assert.EndsWith($"флуд {10 + AiChatMemory.MessagesPerChat - 1}", request.History[^1].Text);
    }

    [Fact]
    public void AnAddressedMessageKeepsItsOwnHiddenLinks()
    {
        Message message = ChatMessage(1, SpeakerUser, "соня, глянь этот скор", entities:
            [new MessageEntity { Type = MessageEntityType.TextLink, Offset = 12, Length = 4, Url = "https://osu.ppy.sh/scores/1" }]);

        Assert.Equal("соня, глянь этот (https://osu.ppy.sh/scores/1) скор",
            AiTriggers.Detect(message, "sosubot", BotId, hasOsuLink: true));
    }
}
