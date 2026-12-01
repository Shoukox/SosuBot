using SosuBot.Database.Models;
using SosuBot.Localization;
using SosuBot.Localization.Languages;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.Helpers.OutputText;

/// <summary>
/// The questions /start asks before the bot is used: text or picture answers (an edit of the welcome message), then,
/// in a private chat, the osu! nickname (a message the user replies to).
/// </summary>
public static class StartOnboarding
{
    public const string CallbackCommand = "start";
    public const string ShowReplyStyleQuestion = "style";
    public const string TextAnswer = "text";
    public const string PicturesAnswer = "pictures";

    private static readonly ILocalization[] Languages = [new Russian(), new English(), new Deutsch()];

    public static InlineKeyboardMarkup ContinueKeyboard(ILocalization language) =>
        new(InlineKeyboardButton.WithCallbackData(language.start_continue,
            $"{CallbackCommand} {ShowReplyStyleQuestion}"));

    public static InlineKeyboardMarkup ReplyStyleKeyboard(ILocalization language) =>
        new(InlineKeyboardButton.WithCallbackData(language.start_replyStyle_text, $"{CallbackCommand} {TextAnswer}"),
            InlineKeyboardButton.WithCallbackData(language.start_replyStyle_pictures, $"{CallbackCommand} {PicturesAnswer}"));

    /// <summary>The reply style a button stands for; <c>null</c> for any other button.</summary>
    public static ReplyStyle? ParseReplyStyle(string? answer) => answer switch
    {
        TextAnswer => ReplyStyle.Text,
        PicturesAnswer => ReplyStyle.Pictures,
        _ => null
    };

    public static string ReplyStyleChosen(ILocalization language, ReplyStyle style) =>
        style == ReplyStyle.Pictures ? language.start_replyStyleChosen_pictures : language.start_replyStyleChosen_text;

    public static ForceReplyMarkup NicknameReplyMarkup(ILocalization language) =>
        new() { InputFieldPlaceholder = language.start_nicknamePlaceholder };

    /// <summary>
    /// Whether the message answers the nickname question: a reply to the bot's question in any language, the chat's
    /// language may have changed since. The question is plain text, so its text comes back exactly as sent.
    /// </summary>
    public static bool IsNicknameAnswer(Message message, long botId) =>
        !string.IsNullOrWhiteSpace(message.Text) &&
        message.ReplyToMessage is { From.Id: var author, Text: { } question } && author == botId &&
        Languages.Any(language => language.start_nicknameQuestion.Trim() == question.Trim());
}
