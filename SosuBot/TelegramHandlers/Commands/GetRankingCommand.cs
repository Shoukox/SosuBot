using SosuBot.Shared;
using Microsoft.Extensions.DependencyInjection;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class GetRankingCommand(BanchoApiV2 osuApiV2, RateLimiterFactory rateLimiterFactory) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/ranking"];
    public static readonly string Description = "показать рейтинг игроков";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;
    private readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    private readonly RateLimiterFactory _rateLimiterFactory = rateLimiterFactory;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        await Context.Reply.WaitAsync();

        var parameters = Context.Update.Text!.GetCommandParameters()!;

        var countryCode = parameters.Length > 0 ? parameters[0] : null;
        List<UserStatistics>? users = await OsuRankings.GetCountryPlayersAsync(_osuApiV2, Playmode.Osu, countryCode, 20,
            Context.CancellationToken);

        if (users == null)
        {
            await Context.Reply.SendAsync(language.error_noRankings);
            return;
        }

        var rankingText = "";
        for (var i = 0; i < users.Count; i++)
            rankingText +=
                $"{i + 1}. {UserHelper.GetUserProfileUrlWrappedInUsernameString(users[i].User!.Id.Value, users[i].User!.Username!)} - <b>{users[i].Pp:N2}pp💪</b>\n";

        var flagEmoji = countryCode == null ? "🌍" : UserHelper.CountryCodeToFlag(countryCode);
        var sendText = LocalizationMessageHelper.CommandRankingTitle(language, $"{flagEmoji}") + rankingText;

        await Context.Reply.SendAsync(sendText);
    }
}

