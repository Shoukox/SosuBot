using SosuBot.Extensions;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Callbacks;

/// <summary>The buttons of /help: a category's commands, or back to the start of the menu.</summary>
public sealed class HelpCallback : CommandBase<CallbackQuery>
{
    public static readonly string Command = HelpMenu.CallbackCommand;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        HelpCategory? category = HelpMenu.Find(language, Context.Update.Data?.Split(' ').ElementAtOrDefault(1));

        await Context.Reply.SendAsync(category is null ? language.help_intro : HelpMenu.Text(language, category),
            HelpMenu.Keyboard(language, category));
        await Context.Reply.AnswerAsync();
    }
}
