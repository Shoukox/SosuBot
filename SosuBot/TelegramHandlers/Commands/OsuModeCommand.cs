using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuModeCommand(BotContext database) : CommandBase<Message>
{
    private readonly BotContext _database = database;

    public static readonly string[] Commands = ["/mode"];
    public static readonly string Description = "установить игровой режим по умолчанию";

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        OsuUser? osuUserInDatabase = await _database.OsuUsers.FindAsync(Context.Update.From!.Id);

        var msgText = Context.Update.Text!;
        var parameters = msgText.GetCommandParameters()!;
        if (parameters.Length == 0)
        {
            await Context.Reply.SendAsync(language.command_mode_usage);
            return;
        }

        Playmode? osuMode = Modes.Parse(parameters[0]);

        if (osuMode is null)
        {
            await Context.Reply.SendAsync(language.error_modeIncorrect);
            return;
        }

        if (osuUserInDatabase is null)
        {
            await Context.Reply.SendAsync(language.error_userNotSetHimself);
            return;
        }

        osuUserInDatabase.OsuMode = osuMode.Value;

        var sendText = LocalizationMessageHelper.CommandSetMode(language, osuUserInDatabase.OsuMode.ToGamemode());
        await Context.Reply.SendAsync(sendText);
    }
}

