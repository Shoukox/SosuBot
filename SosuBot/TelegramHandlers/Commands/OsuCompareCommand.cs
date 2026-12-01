using Microsoft.Extensions.DependencyInjection;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuCompareCommand(PlayerLookup players) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/compare", "/cmp"];
    public static readonly string Description = "[user1] [user2] [mode] сравнить игроков";

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        await Context.Reply.WaitAsync();

        OsuCommandArguments.Parsed? parsedArguments = OsuCommandArguments.Parse(Context.Update.Text!);
        if (parsedArguments is null || !TrySplitPlayers(parsedArguments, out string? firstText, out string? secondText))
        {
            await Context.Reply.SendAsync(language.command_compare_usage);
            return;
        }

        // Without a second player, a reply compares the sender with the author of the replied message.
        PlayerRequest secondRequest;
        if (secondText is not null)
        {
            secondRequest = Context.Update.ToPlayerRequest(secondText, parsedArguments.Playmode,
                replyPicksPlayer: false);
        }
        else if (TelegramPlayerRequests.ReplyAuthor(Context.Update) is { } author && author.Id != Context.Update.From!.Id)
        {
            string authorName = author.Username is { } username ? $"@{username}" : author.FirstName;
            secondRequest = new PlayerRequest(new PlayerTarget.TelegramUser(author.Id, authorName),
                parsedArguments.Playmode, Context.Update.From!.Id);
        }
        else
        {
            await Context.Reply.SendAsync(language.command_compare_usage);
            return;
        }

        PlayerLookupResult first = await players.FindAsync(
            Context.Update.ToPlayerRequest(firstText, parsedArguments.Playmode, replyPicksPlayer: false),
            Context.CancellationToken);
        if (first.Player is not { } user1)
        {
            await Context.Reply.SendAsync(first.ErrorText(language, language.command_compare_usage));
            return;
        }

        // Both players are shown in one mode: the given one, else the first player's.
        PlayerLookupResult second = await players.FindAsync(
            secondRequest with { Mode = first.Mode }, Context.CancellationToken);
        if (second.Player is not { } user2)
        {
            await Context.Reply.SendAsync(second.ErrorText(language, language.command_compare_usage));
            return;
        }

        var acc1 = $"{UserProfileText.Accuracy(user1.Statistics!.HitAccuracy)}%";
        var acc2 = $"{UserProfileText.Accuracy(user2.Statistics!.HitAccuracy)}%";

        var max = new[]
        {
            (user1.Statistics.CountryRank + "# UZ").Length,
            (user1.Statistics.GlobalRank + "#").Length,
            (user1.Statistics.Pp!.Value.ToString("N2") + "pp").Length,
            acc1.Length, $"{user1.Statistics.PlayTime}h".Length,
            user1.Username!.Length
        }.Max();

        string username1 = user1.Username!;
        if (username1.Length >= 12)
        {
            username1 = username1[..9] + "...";
        }

        string username2 = user2.Username!;
        if (username2.Length >= 12)
        {
            username2 = username2[..9] + "...";
        }

        var textToSend = LocalizationMessageHelper.CommandCompare(language,
            first.Mode.ToGamemode(),
            username1.PadRight(max),
            username2,
            ("#" + user1.Statistics.GlobalRank.ReplaceIfNull()).PadRight(max - 1),
            $"#{user2.Statistics.GlobalRank.ReplaceIfNull()}",
            ("#" + user1.Statistics.CountryRank.ReplaceIfNull() + " " + user1.CountryCode).PadRight(max - 1),
            "#" + user2.Statistics.CountryRank.ReplaceIfNull() + " " + user2.CountryCode,
            (user1.Statistics.Pp!.Value.ToString("N2") + "pp").PadRight(max),
            user2.Statistics.Pp!.Value.ToString("N2") + "pp",
            acc1.PadRight(max),
            acc2,
            $"{(user1.Statistics.PlayTime!.Value / 3600 + "h").PadRight(max)}",
            $"{user2.Statistics.PlayTime!.Value / 3600}h"
        );
        await Context.Reply.SendAsync(textToSend);
    }

    /// <summary>
    ///     Splits the arguments into two players. A <c>null</c> first player is the sender; a <c>null</c> second one
    ///     comes from the replied message.
    /// </summary>
    private static bool TrySplitPlayers(
        OsuCommandArguments.Parsed parsedArguments,
        out string? firstText,
        out string? secondText)
    {
        IReadOnlyList<string> parameters = parsedArguments.Parameters;
        bool hasSeparator = parameters.Any(parameter => parameter == "|");
        if (parameters.Count == 0 || (!hasSeparator && parameters.Count != 2))
        {
            // "/compare", "/compare mrekk", "/compare - HateP -": the sender against the named player.
            firstText = null;
            secondText = parameters.Count == 0 ? null : OsuCommandArguments.JoinUsername(parameters);
            return true;
        }

        return OsuCommandArguments.TrySplitPlayers(parsedArguments, out firstText, out secondText);
    }
}