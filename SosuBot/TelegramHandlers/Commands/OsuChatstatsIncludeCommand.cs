using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuChatstatsIncludeCommand(BotContext database) : CommandBase<Message>
{
    private readonly BotContext _database = database;

    public static readonly string[] Commands = ["/include"];
    public static readonly string Description = "[username] включить пользователя обратно в /chatstats";

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        if (Context.Update.Chat.Type == Telegram.Bot.Types.Enums.ChatType.Private)
        {
            await Context.Reply.SendAsync(language.group_onlyForGroups);
            return;
        }
        ChatMember[] chatAdmins = await Context.BotClient.GetChatAdministrators(Context.Update.Chat.Id);
        if (!chatAdmins.Any(m => m.User.Id == Context.Update.From?.Id))
        {
            await Context.Reply.SendAsync(language.group_onlyForAdmins);
            return;
        }
        TelegramChat? chatInDatabase = await _database.TelegramChats.FindAsync(Context.Update.Chat.Id);

        await Context.Reply.WaitAsync();

        var parameters = Context.Update.Text!.GetCommandParameters()!;
        if (parameters.Length == 0)
        {
            await Context.Reply.SendAsync(language.command_include_usage);
            return;
        }

        var osuUsernameToExclude = parameters[0];
        OsuUser? osuUserToExclude = _database.OsuUsers.AsEnumerable().FirstOrDefault(m =>
            m.OsuUsername.Trim().ToLowerInvariant() == osuUsernameToExclude.Trim().ToLowerInvariant());
        if (osuUserToExclude is null)
        {
            await Context.Reply.SendAsync(language.error_userNotFoundInBotsDatabase);
            return;
        }

        chatInDatabase!.ExcludeFromChatstats = chatInDatabase.ExcludeFromChatstats ?? new List<long>();
        if (!chatInDatabase.ExcludeFromChatstats.Contains(osuUserToExclude.OsuUserId))
        {
            await Context.Reply.SendAsync(language.error_userWasNotExcluded);
            return;
        }

        chatInDatabase.ExcludeFromChatstats.Remove(osuUserToExclude.OsuUserId);
        var sendText = LocalizationMessageHelper.ChatstatsIncluded(language, osuUsernameToExclude);
        await Context.Reply.SendAsync(sendText);
    }
}

