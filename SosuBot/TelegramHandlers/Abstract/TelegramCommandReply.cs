using SosuBot.Extensions;
using SosuBot.Localization;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.TelegramHandlers.Abstract;

/// <summary>The <see cref="ICommandReply" /> that talks to Telegram.</summary>
public sealed class TelegramCommandReply : ICommandReply
{
    /// <summary>How long «подождите…» stays at least, so that it does not just flash.</summary>
    public static readonly TimeSpan MinimumWaitingTime = TimeSpan.FromMilliseconds(500);

    private readonly ITelegramBotClient _botClient;
    private readonly Message? _command;
    private readonly CallbackQuery? _button;
    private readonly Func<ILocalization> _language;
    private readonly TimeProvider _time;
    private readonly CancellationToken _cancellationToken;
    private long? _waitingSince;

    private TelegramCommandReply(ITelegramBotClient botClient, Message? command, CallbackQuery? button,
        Func<ILocalization> language, TimeProvider time, CancellationToken cancellationToken)
    {
        _botClient = botClient;
        _command = command;
        _button = button;
        _language = language;
        _time = time;
        _cancellationToken = cancellationToken;
        Message = button?.Message;
    }

    public Message? Message { get; private set; }

    public bool IsWaiting => _waitingSince is not null;

    /// <summary>The reply to a command's message.</summary>
    public static TelegramCommandReply ToCommand(ITelegramBotClient botClient, Message command,
        Func<ILocalization> language, TimeProvider time, CancellationToken cancellationToken) =>
        new(botClient, command, null, language, time, cancellationToken);

    /// <summary>The reply to a button press: the message under the button.</summary>
    public static TelegramCommandReply ToButton(ITelegramBotClient botClient, CallbackQuery button,
        Func<ILocalization> language, TimeProvider time, CancellationToken cancellationToken) =>
        new(botClient, null, button, language, time, cancellationToken);

    public async Task WaitAsync()
    {
        await SendAsync(_language().waiting);
        _waitingSince = _time.GetTimestamp();
    }

    public async Task<Message> SendAsync(string text, InlineKeyboardMarkup? replyMarkup = null,
        string? splitValue = null, bool linkPreviewEnabled = false, ParseMode parseMode = ParseMode.Html)
    {
        await FinishWaitingAsync();
        if (Message is null)
            return Message = await Command.ReplyAsync(_botClient, text, parseMode: parseMode,
                replyMarkup: replyMarkup, splitValue: splitValue, linkPreviewEnabled: linkPreviewEnabled);

        if (HasMedia(Message))
            return Message = await _botClient.EditMessageCaption(Message.Chat.Id, Message.MessageId, text,
                parseMode, replyMarkup: replyMarkup, cancellationToken: _cancellationToken);

        return Message = await Message.EditAsync(_botClient, text, parseMode, replyMarkup, splitValue,
            linkPreviewEnabled);
    }

    public async Task<Message> SendPhotoAsync(InputFile photo, string? caption = null,
        InlineKeyboardMarkup? replyMarkup = null)
    {
        await FinishWaitingAsync();
        if (Message is null)
            return Message = await Command.ReplyPhotoAsync(_botClient, photo, caption, replyMarkup: replyMarkup);

        return Message = await _botClient.EditMessageMedia(Message.Chat.Id, Message.MessageId,
            new InputMediaPhoto(photo) { Caption = caption, ParseMode = ParseMode.Html }, replyMarkup,
            cancellationToken: _cancellationToken);
    }

    public async Task<Message> SendDocumentAsync(InputFile document, string? caption = null,
        InlineKeyboardMarkup? replyMarkup = null)
    {
        await FinishWaitingAsync();
        if (Message is { } text && !HasMedia(text))
        {
            // A file does not replace a text message: the text goes and the file answers the command.
            await _botClient.DeleteMessage(text.Chat.Id, text.MessageId, _cancellationToken);
            Message = null;
        }

        if (Message is null)
            return Message = await Command.ReplyDocumentAsync(_botClient, document, caption,
                replyMarkup: replyMarkup);

        return Message = await _botClient.EditMessageMedia(Message.Chat.Id, Message.MessageId,
            new InputMediaDocument(document) { Caption = caption, ParseMode = ParseMode.Html }, replyMarkup,
            cancellationToken: _cancellationToken);
    }

    public Task AnswerAsync(string? text = null, bool showAlert = false) =>
        _button is null ? Task.CompletedTask : _button.AnswerAsync(_botClient, text, showAlert);

    private Message Command => _command
                               ?? throw new InvalidOperationException("The button's message is not accessible.");

    private async Task FinishWaitingAsync()
    {
        if (_waitingSince is not { } since)
            return;

        _waitingSince = null;
        TimeSpan rest = MinimumWaitingTime - _time.GetElapsedTime(since);
        if (rest > TimeSpan.Zero)
            await Task.Delay(rest, _time, _cancellationToken);
    }

    private static bool HasMedia(Message message) =>
        message.Photo is not null || message.Document is not null || message.Video is not null ||
        message.Animation is not null || message.Audio is not null;
}
