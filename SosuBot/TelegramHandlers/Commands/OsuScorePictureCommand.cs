using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using OsuApi.BanchoV2;
using SosuBot.Beatmaps;
using SosuBot.Players;
using SosuBot.Database;

namespace SosuBot.TelegramHandlers.Commands;

/// <summary>/score as a picture: the player's top score on the beatmap, drawn over the beatmap's background.</summary>
public sealed class OsuScorePictureCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper, BeatmapLookup beatmapLookup, PlayerLookup playerLookup, ScoreCardService scoreCards)
    : OsuScoreCommand(osuApiV2, scoreHelper, cachingHelper, beatmapLookup, playerLookup)
{
    public new static readonly string[] Commands = ["/scorep"];
    public new static readonly string Description = "[beatmap_link или beatmap_id] ваш лучший рекорд на карте картинкой";

    protected override string UsageText(ILocalization language) => language.command_scorePicture_usage;

    protected override async Task SendScoresAsync(ILocalization language, UserExtend player,
        Score[] scores, BeatmapExtended beatmap, BeatmapsetExtended beatmapset, Playmode playmode)
    {
        Score score = scores[0];
        await using MemoryStream picture = await scoreCards.GenerateAsync(
            score, beatmap, beatmapset, playmode, Context.CancellationToken);

        string caption = ScoreCardService.Caption(player.Id!.Value, player.Username!, score, beatmap, beatmapset,
            _scoreHelper);

        await Context.Reply.SendPhotoAsync(new InputFileStream(picture, "score.jpg"), caption);
    }
}
