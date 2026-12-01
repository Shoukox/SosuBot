using Microsoft.EntityFrameworkCore;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class TrackCommand(BotContext database, IOsuPlayerDirectory osuPlayers) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/track"];
    public static readonly string Description = "включить или выключить отслеживание игрока";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        TelegramChat? chatInDatabase = await _database.TelegramChats.FindAsync(Context.Update.Chat.Id);

        await Context.Reply.WaitAsync();

        var parameters = Context.Update.Text!.GetCommandParameters()!;
        if (parameters.Length == 0)
        {
            await Context.Reply.SendAsync(language.track_usage);
            return;
        }

        if (parameters.Length == 1 && parameters[0] == "rm")
        {
            if (chatInDatabase!.TrackedPlayers != null)
            {
                chatInDatabase!.TrackedPlayers = null;
            }

            TrackedPlayerSubscription[] subscriptions = await _database.TrackedPlayerSubscriptions
                .Where(subscription => subscription.ChatId == Context.Update.Chat.Id)
                .ToArrayAsync(Context.CancellationToken);
            _database.TrackedPlayerSubscriptions.RemoveRange(subscriptions);
            await Context.Reply.SendAsync(language.track_cleared);
            return;
        }

        int maxArgsCount = 3;
        if (parameters.Length > maxArgsCount)
        {
            await Context.Reply.SendAsync(language.error_argsLength + "\n" + LocalizationMessageHelper.TrackMaxPlayersPerGroup(language, $"{maxArgsCount}"));
            return;
        }

        List<string> nicknames = [];
        HashSet<int> trackedPlayers = new HashSet<int>();
        foreach (string osuUsername in parameters)
        {
            if (await osuPlayers.FindByNameAsync(osuUsername, null, Context.CancellationToken) is not { } player)
            {
                await Context.Reply.SendAsync(language.error_userNotFound + $"\n({osuUsername.EncodeHtml()})");
                return;
            }

            nicknames.Add(player.Username!);
            trackedPlayers.Add(player.Id!.Value);
        }

        TrackedPlayerSubscription[] existingSubscriptions = await _database.TrackedPlayerSubscriptions
            .Where(subscription => subscription.ChatId == Context.Update.Chat.Id)
            .ToArrayAsync(Context.CancellationToken);
        _database.TrackedPlayerSubscriptions.RemoveRange(
            existingSubscriptions.Where(subscription => !trackedPlayers.Contains(subscription.PlayerId)));

        HashSet<int> existingPlayerIds = existingSubscriptions
            .Select(subscription => subscription.PlayerId)
            .ToHashSet();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach (int playerId in trackedPlayers.Where(playerId => !existingPlayerIds.Contains(playerId)))
        {
            _database.TrackedPlayerSubscriptions.Add(new TrackedPlayerSubscription
            {
                ChatId = Context.Update.Chat.Id,
                PlayerId = playerId,
                StartedAtUtc = now
            });
        }

        chatInDatabase!.TrackedPlayers = trackedPlayers.ToList();
        await Context.Reply.SendAsync(LocalizationMessageHelper.TrackNowTrackingPlayers(language, $"{string.Join(", ", nicknames)}"));
    }
}

