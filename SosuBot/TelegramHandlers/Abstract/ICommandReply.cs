using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.TelegramHandlers.Abstract;

/// <summary>
///     The one message a command answers in. The first reply replaces «подождите…» if the command showed it, and
///     otherwise answers the command's message; later replies edit the same message, which is how progress is shown.
///     A button's reply edits the message under the button.
/// </summary>
public interface ICommandReply
{
    /// <summary>The reply message, once there is one; for a button, the message under it.</summary>
    Message? Message { get; }

    /// <summary>Whether the reply still shows «подождите…».</summary>
    bool IsWaiting { get; }

    /// <summary>
    ///     Shows «подождите…» before long work. It stays at least
    ///     <see cref="TelegramCommandReply.MinimumWaitingTime" />: a quicker reply waits for the rest.
    /// </summary>
    Task WaitAsync();

    /// <param name="splitValue">Where a text longer than one Telegram message may be split.</param>
    Task<Message> SendAsync(string text, InlineKeyboardMarkup? replyMarkup = null, string? splitValue = null,
        bool linkPreviewEnabled = false, ParseMode parseMode = ParseMode.Html);

    Task<Message> SendPhotoAsync(InputFile photo, string? caption = null, InlineKeyboardMarkup? replyMarkup = null);

    Task<Message> SendDocumentAsync(InputFile document, string? caption = null,
        InlineKeyboardMarkup? replyMarkup = null);

    /// <summary>Answers a button press (a toast, or an alert); a command's message has nothing to answer.</summary>
    Task AnswerAsync(string? text = null, bool showAlert = false);
}
