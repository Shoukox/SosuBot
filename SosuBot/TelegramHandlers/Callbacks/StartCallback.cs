using Microsoft.EntityFrameworkCore;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SosuBot.TelegramHandlers.Callbacks;

/// <summary>
/// The buttons of /start: «continue» turns the welcome into the question about text or picture answers with the
/// examples; an answer saves the chat's <see cref="ReplyStyle" /> and, in a private chat, asks for the osu! nickname.
/// </summary>
public sealed class StartCallback(BotContext database, ReplyStyleExamples examples) : CommandBase<CallbackQuery>
{
    public static readonly string Command = StartOnboarding.CallbackCommand;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        string? answer = Context.Update.Data?.Split(' ').ElementAtOrDefault(1);
        if (Context.Update.Message is not { } message)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        if (answer == StartOnboarding.ShowReplyStyleQuestion)
        {
            await AskReplyStyleAsync(language, message);
            await Context.Reply.AnswerAsync();
            return;
        }

        if (StartOnboarding.ParseReplyStyle(answer) is not { } style)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        // In a group the answer is the whole chat's, like its language.
        if (!await TelegramHelper.IsGroupAdmin(Context.BotClient, message.Chat, Context.Update.From.Id))
        {
            await Context.Reply.AnswerAsync(language.group_settingsOnlyForAdmins, showAlert: true);
            return;
        }

        if (await database.TelegramChats.FindAsync([message.Chat.Id], Context.CancellationToken) is { } chat)
            chat.ReplyStyle = style;

        bool privateChat = message.Chat.Type == ChatType.Private;
        string chosen = StartOnboarding.ReplyStyleChosen(language, style);
        await Context.Reply.SendAsync(privateChat ? chosen : $"{chosen}\n\n{language.start_done}");
        await Context.Reply.AnswerAsync();

        if (privateChat)
            await AskNicknameAsync(language, message.Chat.Id, Context.Update.From.Id);
    }

    private async Task AskReplyStyleAsync(ILocalization language, Message message)
    {
        try
        {
            await Context.Reply.SendPhotoAsync(InputFile.FromStream(examples.PictureFor(language), "examples.jpg"),
                language.start_replyStyleQuestion, StartOnboarding.ReplyStyleKeyboard(language));
        }
        catch (ApiRequestException exception) when (exception.ErrorCode == 400)
        {
            // A text message can only become a photo on a recent Bot API; otherwise the question comes as a new
            // message, and the welcome loses its button.
            await Context.Reply.SendAsync(language.start_welcome);
            await Context.BotClient.SendPhoto(message.Chat.Id,
                InputFile.FromStream(examples.PictureFor(language), "examples.jpg"), language.start_replyStyleQuestion,
                ParseMode.Html, replyMarkup: StartOnboarding.ReplyStyleKeyboard(language),
                cancellationToken: Context.CancellationToken);
        }
    }

    private async Task AskNicknameAsync(ILocalization language, long chatId, long userId)
    {
        OsuUser? linked = await database.OsuUsers.FirstOrDefaultAsync(user => user.TelegramId == userId,
            Context.CancellationToken);
        if (linked is { OsuUserId: > 0 })
        {
            await Context.BotClient.SendMessage(chatId,
                $"{language.start_alreadyLinked.Fill([linked.OsuUsername.EncodeHtml()])}\n\n{language.start_done}",
                ParseMode.Html, cancellationToken: Context.CancellationToken);
            return;
        }

        // Plain text: the answer is recognised by the question it replies to (StartOnboarding.IsNicknameAnswer).
        await Context.BotClient.SendMessage(chatId, language.start_nicknameQuestion,
            replyMarkup: StartOnboarding.NicknameReplyMarkup(language), cancellationToken: Context.CancellationToken);
    }
}
