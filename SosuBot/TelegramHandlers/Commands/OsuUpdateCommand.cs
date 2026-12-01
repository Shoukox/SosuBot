using SosuBot.Shared;
using SosuBot.Helpers.OutputText;
using Microsoft.Extensions.Caching.Hybrid;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuUpdateCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, BotContext database, HybridCache cache) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/info", "/update", "/upd", "/up"];
    public static readonly string Description = "[user] обновить информацию об игроке";
    private readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    private readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly BotContext _database = database;
    private readonly HybridCache _cache = cache;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        await Context.Reply.WaitAsync();

        OsuUser? osuUserInDatabase = await _database.OsuUsers.FindAsync(Context.Update.From!.Id);
        if (osuUserInDatabase is null)
        {
            await Context.Reply.SendAsync(language.error_userNotSetHimself);
            return;
        }

        var parameters = Context.Update.Text!.GetCommandParameters()!;
        if (parameters.Length != 0)
        {
            await Context.Reply.SendAsync(language.error_argsLength + $"\n{language.update_onlyInfoAllowed}");
            return;
        }

        string cacheKey = $"osuinfo:{osuUserInDatabase.OsuUserId}:{language.last_humanizerCulture}";
        if (await _cache.GetOrCreateAsync<string>(cacheKey, null!, new() { Flags = HybridCacheEntryFlags.DisableUnderlyingData }) is { } sendMessage)
        {
            await Context.Reply.SendAsync(sendMessage);
            return;
        }

        var userScores = _database.ScoreEntity.Where(m => m.ScoreJson.UserId == osuUserInDatabase!.OsuUserId).ToList();
        bool uzbekPlayer = userScores.Count > 0;

        sendMessage = language.update_info_header.Fill([
                UserHelper.GetUserProfileUrlWrappedInUsernameString((int)osuUserInDatabase.OsuUserId, osuUserInDatabase.OsuUsername)
            ]) + "\n" +
            language.update_info_lastUpdate.Fill([
                TashkentTime.Now.ToString(),
                language.daily_stats_tashkent_time
            ]) + "\n\n";

        if (uzbekPlayer)
        {
            sendMessage += language.update_info_trackingSince.Fill([
                TashkentTime.Of(userScores.MinBy(m => m.ScoreJson.EndedAt)!.ScoreJson.EndedAt!.Value).ToString("dd.MM.yyyy HH:mm:ss"),
                language.daily_stats_tashkent_time
            ]) + "\n";
            sendMessage += language.update_info_trackedScoresSince.Fill([$"{userScores.Count}"]) + "\n";

            ScoreEntity? newestScore = userScores.MaxBy(m => m.ScoreJson.EndedAt);
            if (newestScore?.ScoreJson.EndedAt != null)
            {
                sendMessage += language.update_info_lastScoreAt.Fill([
                    $"{OsuConstants.BaseScoreUrl}{newestScore.ScoreId}",
                    TashkentTime.Of(newestScore.ScoreJson.EndedAt!.Value).ToString("dd.MM.yyyy HH:mm:ss"),
                    language.daily_stats_tashkent_time
                ]) + "\n";
            }

            ScoreEntity[] monthUserScores = userScores.Where(m => m.ScoreJson.EndedAt > DateTime.UtcNow.Date.AddDays(-DateTime.UtcNow.Date.Day + 1)).ToArray();
            sendMessage += language.update_info_scoresThisMonth.Fill([$"{monthUserScores.Length}"]) + "\n";
        }

        string playerRuleset = osuUserInDatabase.OsuMode.ToRuleset();
        GetUserScoresResponse? userBestScores = await _osuApiV2.Users.GetUserScores(osuUserInDatabase.OsuUserId, ScoreType.Best, new() { Limit = 200, Mode = playerRuleset });
        Score[] timeSortedUserBestScores = userBestScores!.Scores.Where(m => m.EndedAt > DateTime.UtcNow.Date.AddDays(-DateTime.UtcNow.Date.Day + 1)).ToArray();
        sendMessage += language.update_info_newTopPlaysThisMonth.Fill([$"{timeSortedUserBestScores.Length}", osuUserInDatabase.OsuMode.ToGamemode()]) + "\n";
        sendMessage += language.update_info_detailedStats.Fill([$"https://ameobea.me/osutrack/user/{osuUserInDatabase!.OsuUsername}"]) + "\n\n";

        Score[] lastBestScores = userBestScores!.Scores.OrderByDescending(m => m.EndedAt).ToArray();
        int newTopPlays = Math.Min(5, lastBestScores.Length);
        if (newTopPlays > 0)
        {
            sendMessage += language.update_info_lastTopScoresTitle.Fill([$"{newTopPlays}"]) + "\n";
            for (int i = 0; i < newTopPlays; i++)
            {
                sendMessage += language.update_info_lastTopScoresEntry.Fill([
                        $"{userBestScores.Scores.IndexOf(lastBestScores[i]) + 1}",
                        ScoreText.Link(lastBestScores[i].Id.GetValueOrDefault(0), $"{_scoreHelper.GetFormattedNumConsideringNull(lastBestScores[i].Pp, format: "N0")}pp"),
                        TashkentTime.Of(lastBestScores[i].EndedAt!.Value).ToString("dd.MM.yyyy HH:mm:ss"),
                        language.daily_stats_tashkent_time
                    ]) + "\n";
            }
        }

        await _cache.SetAsync(cacheKey, sendMessage, new() { Expiration = TimeSpan.FromHours(2) });

        await Context.Reply.SendAsync(sendMessage);
    }
}

