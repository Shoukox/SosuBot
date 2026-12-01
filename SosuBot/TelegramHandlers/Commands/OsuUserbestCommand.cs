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
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.TelegramHandlers.Commands;

public class OsuUserbestCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, BotContext database, PlayerLookup playerLookup) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/userbest", "/best"];
    public static readonly string Description = "[user] [mode] лучшие игры игрока";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;
    private readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    private readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        TelegramChat? chatInDatabase = await _database.TelegramChats.FindAsync(Context.Update.Chat.Id);

        await Context.Reply.WaitAsync();

        OsuCommandArguments.Parsed? parsedArguments = OsuCommandArguments.Parse(Context.Update.Text!);
        if (parsedArguments is null)
        {
            await Context.Reply.SendAsync(language.command_userbest_usage);
            return;
        }

        PlayerLookupResult lookup = await playerLookup.FindAsync(
            Context.Update.ToPlayerRequest(OsuCommandArguments.JoinUsername(parsedArguments.Parameters),
                parsedArguments.Playmode),
            Context.CancellationToken);
        if (lookup.Player is not { } player)
        {
            await Context.Reply.SendAsync(lookup.ErrorText(language, language.command_userbest_usage));
            return;
        }

        string ruleset = lookup.Mode.ToRuleset();
        string osuUsernameForUserbest = player.Username!;
        long osuUserIdForUserbest = player.Id!.Value;

        Score[] bestScores = (await _osuApiV2.Users.GetUserScores(osuUserIdForUserbest, ScoreType.Best,
            new GetUserScoreQueryParameters { Limit = UserBestPages.PageSize, Mode = ruleset }))!.Scores;

        if (bestScores.Length == 0)
        {
            await Context.Reply.SendAsync(language.error_noBestScores);
            return;
        }

        await SendAsync(language, player, lookup.Mode, bestScores,
            UserBestPages.Keyboard(0, osuUserIdForUserbest, lookup.Mode, osuUsernameForUserbest));
    }

    /// <summary>Answers with the first page of the player's best scores.</summary>
    protected virtual Task SendAsync(ILocalization language, UserExtend player, Playmode mode, Score[] scores,
        InlineKeyboardMarkup keyboard) =>
        Context.Reply.SendAsync(
            UserBestPages.Text(language, player.Id!.Value, player.Username!, mode, scores, 0), replyMarkup: keyboard);
}

