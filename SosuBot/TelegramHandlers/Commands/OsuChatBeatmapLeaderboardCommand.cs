using SosuBot.Helpers.OutputText;
using SosuBot.Graphics;
using Microsoft.Extensions.DependencyInjection;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Beatmaps;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuChatBeatmapLeaderboardCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper, RateLimiterFactory rateLimiterFactory, BotContext database, BeatmapLookup beatmapLookup) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/beatmap_leaderboard", "/bl"];
    public static readonly string Description = "таблица лидеров чата на карте";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;
    private const string BeatmapLeaderboardApiRateLimitKey = "command:beatmap-leaderboard:osu-api";
    private readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    private readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly CachingHelper _cachingHelper = cachingHelper;
    private readonly TokenBucketRateLimiter _beatmapLeaderboardApiRateLimiter =
        rateLimiterFactory.Get(RateLimiterFactory.RateLimitPolicy.BeatmapLeaderboard);
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        // OsuUser? osuUserInDatabase = await _database.OsuUsers.FindAsync(Context.Update.From!.Id);
        // if (osuUserInDatabase is null || !osuUserInDatabase.IsAdmin)
        // {
        //     await Context.Reply.SendAsync(language.beatmapLeaderboard_adminOnly);
        //     return;
        // }
        TelegramChat? chatInDatabase = await _database.TelegramChats.FindAsync(Context.Update.Chat.Id);
        await Context.Reply.WaitAsync();

        if (chatInDatabase is null)
        {
            await Context.Reply.SendAsync(language.error_baseMessage);
            return;
        }

        (BeatmapRequest beatmapRequest, _) =
            Context.Update.ToBeatmapRequest(OsuCommandArguments.GetParameters(Context.Update.Text!));
        // Up to two osu! requests: the set of a set link and the beatmap.
        await WaitForBeatmapLeaderboardApiRequestAsync();
        BeatmapLookupResult beatmapResult = await beatmapLookup.FindAsync(beatmapRequest, Context.CancellationToken);
        if (beatmapResult.Beatmap is not { } beatmap)
        {
            await Context.Reply.SendAsync(beatmapResult.Outcome == BeatmapLookupOutcome.NotFound
                ? language.beatmapLeaderboard_failedBeatmapInfo
                : language.error_baseMessage + "\n" + language.beatmapLeaderboard_lastBeatmapNotFound);
            return;
        }

        int beatmapId = beatmap.Id!.Value;
        BeatmapsetExtended? beatmapset = beatmapResult.Beatmapset;
        await beatmapLookup.RememberAsync(Context.Update.Chat.Id, beatmapId, Context.CancellationToken);

        if (beatmapset is null && beatmap.BeatmapsetId is { } beatmapsetIdForTitle)
        {
            await WaitForBeatmapLeaderboardApiRequestAsync();
            beatmapset = await _cachingHelper.GetOrCacheBeatmapset(beatmapsetIdForTitle, _osuApiV2);
        }

        var foundChatMembers = new List<OsuUser>();
        chatInDatabase.ExcludeFromChatstats = chatInDatabase.ExcludeFromChatstats ?? new List<long>();
        foreach (var memberId in chatInDatabase.ChatMembers!)
        {
            OsuUser? foundMember = await _database.OsuUsers.FindAsync(memberId);
            if (foundMember != null && !chatInDatabase.ExcludeFromChatstats.Contains(foundMember.OsuUserId))
                foundChatMembers.Add(foundMember);
        }
        foundChatMembers = foundChatMembers.DistinctBy(m => m.OsuUserId).ToList();

        int estimatedSeconds = foundChatMembers.Count + (beatmapset is null ? 0 : 1);
        await Context.Reply.SendAsync(LocalizationMessageHelper.BeatmapLeaderboardProgress(language,
            $"{foundChatMembers.Count}",
            $"{estimatedSeconds:N0}"
        ));

        Playmode playmode = Modes.FromId(beatmap.ModeInt) ?? Playmode.Osu;
        string ruleset = playmode.ToRuleset();
        List<OsuApi.BanchoV2.Models.Score> foundScores = new();
        foreach (OsuUser osuUser in foundChatMembers)
        {
            await WaitForBeatmapLeaderboardApiRequestAsync();
            GetUserBeatmapScoreResponse? scores = await _osuApiV2.Beatmaps.GetUserBeatmapScore(beatmapId, osuUser.OsuUserId, new() { Mode = ruleset });
            if (scores?.BeatmapUserScore?.Score is { } score)
            {
                foundScores.Add(score);
            }
        }
        foundScores = foundScores.OrderByDescending(s => s.TotalScore).ToList();

        string beatmapTitle = beatmapset?.Title?.EncodeHtml() ?? "—";
        string beatmapDifficulty = beatmap.Version?.EncodeHtml() ?? "—";
        string beatmapStars = ScoreFormat.Stars(beatmap.DifficultyRating);
        string sendMessage = $"<i>({playmode.ToGamemode()})</i> <b>{beatmapTitle} [{beatmapDifficulty}]</b> — <b>{beatmapStars}⭐️</b>\n\n";

        for (int i = 0; i < foundScores.Count; i++)
        {
            Score score = foundScores[i];
            sendMessage += $"{i + 1}. <b>{score.User?.Username}</b> - <b><i>{ScoreFormat.AccuracyOfFraction(score.Accuracy)}</i></b>%🎯 - {score.Statistics!.Miss}❌ - <b><u>{ScoreText.Link(score.Id!.Value, $"{score.Pp:N2}pp")}💪</u></b>\n";
        }

        if (foundScores.Count == 0)
        {
            sendMessage += language.beatmapLeaderboard_noScoresFromChat;
        }

        await Context.Reply.SendAsync(sendMessage);
    }

    private Task WaitForBeatmapLeaderboardApiRequestAsync() =>
        _beatmapLeaderboardApiRateLimiter.WaitAsync(
            BeatmapLeaderboardApiRateLimitKey,
            Context.CancellationToken);
}
