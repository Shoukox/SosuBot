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
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.TelegramHandlers.Callbacks;

public class OsuUserBestCallback(BanchoApiV2 osuApiV2) : CommandBase<CallbackQuery>
{
    public static readonly string Command = UserBestPages.CallbackCommand;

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

        await Context.Reply.SendAsync(
            UserBestPages.Text(language, request.PlayerId, request.PlayerName, request.Mode, scores, request.Page),
            replyMarkup: UserBestPages.Keyboard(request.Page, request.PlayerId, request.Mode, request.PlayerName));
        await Context.Reply.AnswerAsync();
    }
}
