using SosuBot.Database;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuSetCommand(IOsuPlayerDirectory osuPlayers, BotContext database) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/set"];
    public static readonly string Description = "[user] добавить/изменить свой ник в боте";

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        string osuUsername = string.Join(' ', Context.Update.Text!.GetCommandParameters()!);
        if (string.IsNullOrEmpty(osuUsername))
        {
            await Context.Reply.SendAsync(language.command_set_usage);
            return;
        }

        PlayerLink? link = await PlayerLinking.LinkAsync(database, osuPlayers, Context.Update.From!.Id, osuUsername,
            Context.CancellationToken);
        await Context.Reply.SendAsync(link is null ? language.error_userNotFound : link.Text(language));
    }
}
