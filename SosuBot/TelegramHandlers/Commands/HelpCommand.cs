using SosuBot.Extensions;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

/// <summary>A short message with a button per category of commands (<see cref="HelpMenu" />).</summary>
public sealed class HelpCommand : CommandBase<Message>
{
    public static readonly string[] Commands = ["/help"];
    public static readonly string Description = "команды бота с примерами";

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        await Context.Reply.SendAsync(language.help_intro, HelpMenu.Keyboard(language));
    }
}
