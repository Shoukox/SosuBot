using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuChatstatsCommand(BotContext database) : CommandBase<Message>
{
    private readonly BotContext _database = database;

    public static readonly string[] Commands = ["/chatstats", "/stats"];
    public static readonly string Description = "топ-10 игроков в чате";

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        if (Context.Update.Chat.Type == Telegram.Bot.Types.Enums.ChatType.Private)
        {
            await Context.Reply.SendAsync(language.group_onlyForGroups);
            return;
        }
        TelegramChat? chatInDatabase = await _database.TelegramChats.FindAsync(Context.Update.Chat.Id);
        if (chatInDatabase is null)
        {
            await Context.Reply.SendAsync(language.error_baseMessage);
            return;
        }

        var parameters = Context.Update.Text!.GetCommandParameters()!;

        await Context.Reply.WaitAsync();

        Playmode playmode = Playmode.Osu;
        if (parameters.Length == 1)
        {
            Playmode? ruleset = Modes.Parse(parameters[0]);
            if (ruleset is null)
            {
                await Context.Reply.SendAsync(language.error_modeIncorrect);
                return;
            }

            playmode = ruleset.Value;
        }

        List<long> memberIds = (chatInDatabase.ChatMembers ?? []).Distinct().ToList();
        if (chatInDatabase.ChatMembers is null || !chatInDatabase.ChatMembers.SequenceEqual(memberIds))
            chatInDatabase.ChatMembers = memberIds;

        var foundChatMembers = new List<OsuUser>();
        chatInDatabase.ExcludeFromChatstats ??= [];
        foreach (long memberId in memberIds)
        {
            OsuUser? foundMember = await _database.OsuUsers.FindAsync(memberId);
            if (foundMember != null && !chatInDatabase.ExcludeFromChatstats.Contains(foundMember.OsuUserId))
                foundChatMembers.Add(foundMember);
        }

        foundChatMembers = foundChatMembers
            .GroupBy(m => m.OsuUserId > 0 ? $"osu:{m.OsuUserId}" : $"telegram:{m.TelegramId}")
            .Select(group => group.OrderByDescending(m => m.GetPP(playmode)).First())
            .GroupBy(m => string.IsNullOrWhiteSpace(m.OsuUsername)
                ? $"telegram:{m.TelegramId}"
                : m.OsuUsername.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(m => m.GetPP(playmode)).First())
            .OrderByDescending(m => m.GetPP(playmode))
            .Take(10)
            .ToList();

        var sendText = LocalizationMessageHelper.ChatstatsTitle(language, playmode.ToGamemode());

        var i = 1;
        foreach (OsuUser chatMember in foundChatMembers)
        {
            sendText += LocalizationMessageHelper.ChatstatsRow(language,
                $"{i}",
                $"{chatMember.OsuUsername}",
                $"{chatMember.GetPP(playmode):N2}"
            );
            i += 1;
        }

        sendText += language.command_chatstats_end;
        await Context.Reply.SendAsync(sendText);
    }
}

