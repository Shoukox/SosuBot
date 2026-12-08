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
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.TelegramHandlers.Commands;

/// <summary>
/// /userbest in a chat that chose pictures in /start: the list as the profile on the website shows it. It has no
/// command of its own.
/// </summary>
public sealed class OsuUserbestPictureCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, BotContext database,
    PlayerLookup playerLookup, ScoreListCardService cards)
    : OsuUserbestCommand(osuApiV2, scoreHelper, database, playerLookup)
{
    protected override async Task SendAsync(ILocalization language, UserExtend player, Playmode mode, Score[] scores,
        InlineKeyboardMarkup keyboard)
    {
        (Score Score, int Number)[] numbered = scores.Select(UserBestPages.Numbered(0)).ToArray();
        await using MemoryStream picture = await cards.BestPageAsync(language, numbered, mode, player.ScoresBestCount,
            Context.CancellationToken);
        await Context.Reply.SendPhotoAsync(new InputFileStream(picture, "userbest.png"),
            ScoreListCardService.Caption(player.Id!.Value, player.Username!, mode, numbered),
            keyboard);
    }
}
