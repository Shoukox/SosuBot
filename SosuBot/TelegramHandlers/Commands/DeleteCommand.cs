using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class DeleteCommand(BotContext database) : CommandBase<Message>
{
    private readonly BotContext _database = database;

    public static readonly string[] Commands = ["/del"];
    public static readonly string Description = "удалить сообщение";

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        OsuUser? osuUserInDatabase = await _database.OsuUsers.FindAsync(Context.Update.From!.Id);
        if (osuUserInDatabase is null || !osuUserInDatabase.IsAdmin)
        {
            await Context.Reply.SendAsync(language.admin_accessDenied);
            return;
        }

        if (Context.Update.ReplyToMessage != null)
            await Context.BotClient.DeleteMessage(Context.Update.ReplyToMessage.Chat.Id,
                Context.Update.ReplyToMessage.MessageId);
    }
}
