using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

/// <summary>
/// /lastbest in a chat that chose pictures in /start: the scores in a list like /userbest. It has no command of its own.
/// </summary>
public sealed class OsuLastBestPictureCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper,
    RateLimiterFactory rateLimiterFactory, BotContext database, PlayerLookup playerLookup, ScoreListCardService cards)
    : OsuLastBestCommand(osuApiV2, scoreHelper, cachingHelper, rateLimiterFactory, database, playerLookup)
{
    protected override async Task SendAsync(ILocalization language, UserExtend player, Playmode mode,
        (Score Score, int Place)[] scores)
    {
        if (scores.Length == 0)
        {
            await Context.Reply.SendAsync(language.error_noBestScores);
            return;
        }

        await using MemoryStream picture = await cards.LatestBestAsync(language, scores, mode, Context.CancellationToken);
        await Context.Reply.SendPhotoAsync(new InputFileStream(picture, "lastbest.png"),
            ScoreListCardService.Caption(player.Id!.Value, player.Username!, mode, scores));
    }
}
