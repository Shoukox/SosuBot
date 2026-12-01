using SosuBot.Localization;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot;
using Telegram.Bot.Args;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests;
using Telegram.Bot.Requests.Abstractions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>The test adapter of the reply seam: what the command answered, in order.</summary>
internal sealed class RecordingCommandReply : ICommandReply
{
    public const string Waiting = "<waiting>";

    public List<string> Sent { get; } = [];
    public List<(string? Text, bool ShowAlert)> Answers { get; } = [];
    public Message? Message { get; private set; }
    public bool IsWaiting { get; private set; }

    public Task WaitAsync()
    {
        Sent.Add(Waiting);
        IsWaiting = true;
        return Task.CompletedTask;
    }

    public Task<Message> SendAsync(string text, InlineKeyboardMarkup? replyMarkup = null, string? splitValue = null,
        bool linkPreviewEnabled = false, ParseMode parseMode = ParseMode.Html) => Record(text);

    public Task<Message> SendPhotoAsync(InputFile photo, string? caption = null,
        InlineKeyboardMarkup? replyMarkup = null) => Record("<photo> " + caption);

    public Task<Message> SendDocumentAsync(InputFile document, string? caption = null,
        InlineKeyboardMarkup? replyMarkup = null) => Record("<document> " + caption);

    public Task AnswerAsync(string? text = null, bool showAlert = false)
    {
        Answers.Add((text, showAlert));
        return Task.CompletedTask;
    }

    private Task<Message> Record(string text)
    {
        Sent.Add(text);
        IsWaiting = false;
        return Task.FromResult(Message = new Message { Id = 1, Chat = new Chat { Id = 1 }, Text = text });
    }
}

/// <summary>Rate limits in memory: a key may run a policy <see cref="Allowed" /> times.</summary>
internal sealed class InMemoryCommandRateLimits : ICommandRateLimits
{
    private readonly Dictionary<(RateLimiterFactory.RateLimitPolicy, long), int> _spent = [];

    public int Allowed { get; init; } = int.MaxValue;
    public List<(RateLimiterFactory.RateLimitPolicy Policy, long Key)> Checks { get; } = [];

    public Task<bool> IsAllowedAsync(RateLimiterFactory.RateLimitPolicy policy, long key, int cost = 1)
    {
        Checks.Add((policy, key));
        int spent = _spent.GetValueOrDefault((policy, key)) + cost;
        _spent[(policy, key)] = spent;
        return Task.FromResult(spent <= Allowed);
    }
}

/// <summary>A clock that moves only when told to; a delay passes at once and is recorded.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private long _ticks;

    public List<TimeSpan> Delays { get; } = [];

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _ticks;

    public void Advance(TimeSpan time) => _ticks += time.Ticks;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Delays.Add(dueTime);
        _ticks += dueTime.Ticks;
        ThreadPool.QueueUserWorkItem(_ => callback(state));
        return new PassedTimer();
    }

    private sealed class PassedTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>A Telegram that records the requests and answers each with a plausible message.</summary>
internal sealed class FakeBotClient : ITelegramBotClient
{
    private int _nextMessageId = 100;

    public List<IRequest> Requests { get; } = [];

    public bool LocalBotServer => false;
    public long BotId => 42;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);
    public IExceptionParser ExceptionsParser { get; set; } = new DefaultExceptionParser();

    public event AsyncEventHandler<ApiRequestEventArgs>? OnMakingApiRequest { add { } remove { } }
    public event AsyncEventHandler<ApiResponseEventArgs>? OnApiResponseReceived { add { } remove { } }

    public IEnumerable<T> Sent<T>() where T : IRequest => Requests.OfType<T>();

    public Task<TResponse> SendRequest<TResponse>(IRequest<TResponse> request,
        CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        object response = request switch
        {
            SendMessageRequest send => NewMessage(send.ChatId, text: send.Text),
            EditMessageTextRequest edit => new Message
                { Id = edit.MessageId, Chat = ChatOf(edit.ChatId), Text = edit.Text },
            EditMessageCaptionRequest edit => new Message
                { Id = edit.MessageId, Chat = ChatOf(edit.ChatId), Caption = edit.Caption, Photo = [Photo()] },
            EditMessageMediaRequest edit => new Message
                { Id = edit.MessageId, Chat = ChatOf(edit.ChatId), Photo = [Photo()] },
            SendPhotoRequest send => NewMessage(send.ChatId, photo: true),
            SendDocumentRequest send => NewMessage(send.ChatId, document: true),
            _ when typeof(TResponse) == typeof(bool) => true,
            _ => throw new NotSupportedException(request.GetType().Name)
        };
        return Task.FromResult((TResponse)response);
    }

    public Task<bool> TestApi(CancellationToken cancellationToken = default) => Task.FromResult(true);

    public Task DownloadFile(string filePath, Stream destination, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task DownloadFile(TGFile file, Stream destination, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    private Message NewMessage(ChatId? chatId, string? text = null, bool photo = false, bool document = false) =>
        new()
        {
            Id = _nextMessageId++,
            Chat = ChatOf(chatId),
            Text = text,
            Photo = photo ? [Photo()] : null,
            Document = document ? new Document { FileId = "document" } : null
        };

    private static Chat ChatOf(ChatId? chatId) => new() { Id = chatId?.Identifier ?? 0 };

    private static PhotoSize Photo() => new() { FileId = "photo" };
}

/// <summary>Builds what a command gets for one Telegram message.</summary>
internal static class TestCommands
{
    public const long ChatId = -100;
    public const long SenderId = 1;

    public static Message MessageFrom(string text, long senderId = SenderId, Message? replyTo = null) => new()
    {
        Id = 10,
        Text = text,
        Chat = new Chat { Id = ChatId, Type = ChatType.Supergroup },
        From = new User { Id = senderId, FirstName = "Sender" },
        ReplyToMessage = replyTo
    };

    public static CommandContext<Message> ContextFor(Message message, ICommandReply reply, ILocalization language) =>
        new(new FakeBotClient(), message, reply, () => language, CancellationToken.None);

    /// <summary>Runs the command for <paramref name="text" /> and returns everything it answered.</summary>
    public static async Task<List<string>> RunAsync(CommandBase<Message> command, string text,
        ILocalization language, long senderId = SenderId)
    {
        var reply = new RecordingCommandReply();
        command.SetContext(ContextFor(MessageFrom(text, senderId), reply, language));
        await command.ExecuteAsync();
        return reply.Sent;
    }
}
