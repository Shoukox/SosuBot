using SosuBot.Helpers.OutputText;
using SosuBot.Graphics;
using Microsoft.Extensions.DependencyInjection;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Calculators;
using SosuBot.Extensions;
using SosuBot.PerformanceCalculator;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public class OsuLastBestCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper, RateLimiterFactory rateLimiterFactory, BotContext database, PlayerLookup playerLookup) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/lastbest", "/lb"];
    public static readonly string Description = "[user] [mode] последние лучшие игры игрока";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;

    /// <summary>The most scores one message shows.</summary>
    private const int MaxScores = 10;
    private readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    private readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly CachingHelper _cachingHelper = cachingHelper;
    private readonly RateLimiterFactory _rateLimiterFactory = rateLimiterFactory;
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        TelegramChat? chatInDatabase = await _database.TelegramChats.FindAsync(Context.Update.Chat.Id);

        await Context.Reply.WaitAsync();

        OsuCommandArguments.Parsed? parsedArguments = OsuCommandArguments.Parse(Context.Update.Text!);
        if (parsedArguments is null)
        {
            await Context.Reply.SendAsync(language.command_lastBest_usage);
            return;
        }

        // "/lb 5", "/lb mrekk 5": a number at the end is how many scores to show.
        List<string> parameters = parsedArguments.Parameters.ToList();
        var limit = 1;
        if (parameters.Count > 0 && int.TryParse(parameters[^1], out int parsedLimit))
        {
            if (parsedLimit <= 0)
            {
                await Context.Reply.SendAsync(language.command_lastBest_usage);
                return;
            }

            limit = Math.Min(parsedLimit, MaxScores);
            parameters.RemoveAt(parameters.Count - 1);
        }

        PlayerLookupResult lookup = await playerLookup.FindAsync(
            Context.Update.ToPlayerRequest(OsuCommandArguments.JoinUsername(parameters), parsedArguments.Playmode),
            Context.CancellationToken);
        if (lookup.Player is not { } player)
        {
            await Context.Reply.SendAsync(lookup.ErrorText(language, language.command_lastBest_usage));
            return;
        }

        string ruleset = lookup.Mode.ToRuleset();

        GetUserScoresResponse? userBestScores = await _osuApiV2.Users.GetUserScores(player.Id!.Value, ScoreType.Best, new() { Limit = 200, Mode = ruleset });
        Score[] timeSortedUserBestScores = userBestScores!.Scores.Where(m => m.EndedAt > DateTime.UtcNow.Date.AddDays(-DateTime.UtcNow.Date.Day + 1)).ToArray();
        Score[] lastBestScores = userBestScores!.Scores.OrderByDescending(m => m.EndedAt).Take(limit).ToArray();

        await SendAsync(language, player, lookup.Mode, lastBestScores
            .Select(score => (score, Array.IndexOf(userBestScores.Scores, score) + 1)).ToArray());
    }

    /// <summary>Answers with the scores, the newest first, each with its place among the player's best.</summary>
    protected virtual async Task SendAsync(ILocalization language, UserExtend player, Playmode mode,
        (Score Score, int Place)[] scores)
    {
        BeatmapExtended[] beatmaps = scores
            .Select(async entry => await _cachingHelper.GetOrCacheBeatmap(entry.Score.Beatmap!.Id!.Value, _osuApiV2))
            .Select(t => t.Result).ToArray()!;

        var textToSend =
            $"{UserHelper.GetUserProfileUrlWrappedInUsernameString(player.Id!.Value, $"<b>{player.Username.EncodeHtml()}</b>")}\n\n";
        for (var i = 0; i <= scores.Length - 1; i++)
            textToSend += $"{scores[i].Place}. " + ScoreText.Of(language, scores[i].Score, mode, beatmaps[i]);

        await Context.Reply.SendAsync(textToSend, splitValue: "\n\n");
    }
}

