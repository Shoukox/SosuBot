using SosuBot.Helpers.OutputText;
using SosuBot.Graphics;
using Microsoft.Extensions.DependencyInjection;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Calculators;
using SosuBot.Extensions;
using SosuBot.PerformanceCalculator;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.TelegramHandlers.Callbacks;

/// <summary>The page buttons of /userbest: turn the page in the form the message has, text or picture.</summary>
public class OsuUserBestCallback(BanchoApiV2 osuApiV2, PlayerLookup playerLookup, ScoreListCardService cards) : CommandBase<CallbackQuery>
{
    public static readonly string Command = UserBestPages.CallbackCommand;

    /// <summary>Every click on a picture draws a new one, unlike the text.</summary>
    public override RateLimiterFactory.RateLimitPolicy? RateLimit =>
        IsPicture ? RateLimiterFactory.RateLimitPolicy.Command : null;

    private bool IsPicture => Context.Update.Message?.Photo is not null;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        if (UserBestPages.Parse(Context.Update.Data) is not { } request)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        Score[] scores = (await osuApiV2.Users.GetUserScores(request.PlayerId, ScoreType.Best,
            new GetUserScoreQueryParameters
            {
                Mode = request.Mode.ToRuleset(), Limit = UserBestPages.PageSize, Offset = request.Page * UserBestPages.PageSize
            }))?.Scores ?? [];
        // Past the last page there is nothing to show; the message stays as it is.
        if (scores.Length == 0)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        InlineKeyboardMarkup keyboard =
            UserBestPages.Keyboard(request.Page, request.PlayerId, request.Mode, request.PlayerName);
        if (IsPicture)
        {
            // The number of best scores next to the title is only in the profile.
            PlayerLookupResult lookup = await playerLookup.FindAsync(
                new PlayerRequest(new PlayerTarget.OsuId(request.PlayerId), request.Mode, Context.Update.From.Id),
                Context.CancellationToken);
            (Score Score, int Number)[] numbered = scores.Select(UserBestPages.Numbered(request.Page)).ToArray();
            await using MemoryStream picture =
                await cards.BestPageAsync(language, numbered, request.Mode, lookup.Player?.ScoresBestCount,
                    Context.CancellationToken);
            await Context.Reply.SendPhotoAsync(new InputFileStream(picture, "userbest.png"),
                ScoreListCardService.Caption(request.PlayerId, request.PlayerName, request.Mode, numbered), keyboard);
        }
        else
        {
            await Context.Reply.SendAsync(
                UserBestPages.Text(language, request.PlayerId, request.PlayerName, request.Mode, scores, request.Page),
                replyMarkup: keyboard);
        }

        await Context.Reply.AnswerAsync();
    }
}
