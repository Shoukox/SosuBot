using SosuBot.Extensions;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

/// <summary>A welcome with what the bot does, and a button that starts the setup questions (<see cref="StartOnboarding" />).</summary>
public sealed class StartCommand : CommandBase<Message>
{
    public static readonly string[] Commands = ["/start"];
    public static readonly string Description = "запустить бота и настроить его";

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        await Context.Reply.SendAsync(language.start_welcome, StartOnboarding.ContinueKeyboard(language));
    }
}
