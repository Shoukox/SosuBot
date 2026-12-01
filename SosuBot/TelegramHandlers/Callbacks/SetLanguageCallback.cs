using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.Localization.Languages;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SosuBot.TelegramHandlers.Callbacks;

public sealed class SetLanguageCallback(BotContext database) : CommandBase<CallbackQuery>
{
    public static readonly string Command = "lang";

    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        if (!await TelegramHelper.IsGroupAdmin(Context.BotClient, Context.Update.Message!.Chat, Context.Update.From.Id))
        {
            await Context.Reply.AnswerAsync(language.group_onlyForAdmins, showAlert: true);
            return;
        }

        var parameters = Context.Update.Data!.Split(' ');
        var selectedLanguage = parameters.Length >= 2 ? parameters[1] : Language.Russian;

        var chatId = Context.Update.Message?.Chat.Id;
        if (chatId is null)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        TelegramChat? chat = await _database.TelegramChats.FindAsync(chatId.Value);
        if (chat is null)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        chat.LanguageCode = selectedLanguage switch
        {
            var value when value.StartsWith(Language.English, StringComparison.OrdinalIgnoreCase) => Language.English,
            var value when value.StartsWith(Language.German, StringComparison.OrdinalIgnoreCase) => Language.German,
            _ => Language.Russian
        };

        ILocalization selectedLocalization = chat.LanguageCode switch
        {
            Language.English => (ILocalization)new English(),
            Language.German => new Deutsch(),
            _ => new Russian()
        };

        await Context.Reply.SendAsync(selectedLocalization.settings_language_changedSuccessfully);
        await Context.Reply.AnswerAsync();
    }
}
