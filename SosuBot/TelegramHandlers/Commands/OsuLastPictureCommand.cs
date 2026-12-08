using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Beatmaps;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.Services;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

/// <summary>
/// /last, /l and /ll in a chat that chose pictures in /start: a score card like /scorep for one score, a list in one
/// picture for several (<see cref="MaxListedScores" /> at most). It has no command of its own.
/// </summary>
public class OsuLastPictureCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper,
    ILogger<OsuLastCommand> logger, PlayEvaluator playEvaluator, BeatmapLookup beatmapLookup, PlayerLookup playerLookup,
    ScoreCardService scoreCards, ScoreListCardService listCards, bool onlyPassed = false)
    : OsuLastCommand(osuApiV2, scoreHelper, cachingHelper, logger, playEvaluator, beatmapLookup, playerLookup, onlyPassed)
{
    /// <summary>The most scores one picture lists: each takes a cover and a pp calculation.</summary>
    public const int MaxListedScores = 10;

    protected override int MaxScores => MaxListedScores;

    protected override async Task<bool> SendPictureAsync(ILocalization language, UserExtend player, Playmode mode,
        Score[] scores, BeatmapExtended[] beatmaps)
    {
        await RememberAsync(beatmaps[0]);

        var plays = new List<RecentPlay>();
        for (var i = 0; i < scores.Length; i++)
        {
            Score score = await cachingHelper.GetOrCacheScore(scores[i].Id!.Value, osuApiV2) ?? scores[i];
            Playmode playmode = Modes.FromId(score.RulesetId) ?? Modes.FromId(scores[i].RulesetId) ??
                Modes.FromId(beatmaps[i].ModeInt) ?? Playmode.Osu;
            plays.Add(new RecentPlay(score, beatmaps[i], playmode, score.Beatmapset ?? scores[i].Beatmapset));
        }

        if (plays.Count == 1)
        {
            await SendCardAsync(language, player, mode, plays[0]);
            return true;
        }

        await using MemoryStream picture = await listCards.RecentAsync(language, plays, Context.CancellationToken);
        await Context.Reply.SendPhotoAsync(new InputFileStream(picture, "last.png"),
            ScoreListCardService.Caption(player.Id!.Value, player.Username!, mode,
                plays.Select((play, i) => (play.Score, i + 1))));
        return true;
    }

    private async Task SendCardAsync(ILocalization language, UserExtend player, Playmode mode, RecentPlay play)
    {
        BeatmapsetExtended? beatmapset =
            await cachingHelper.GetOrCacheBeatmapset(play.Beatmap.BeatmapsetId!.Value, osuApiV2);
        await using MemoryStream picture = await scoreCards.GenerateAsync(play.Score, play.Beatmap, beatmapset, play.Mode,
            Context.CancellationToken);
        await Context.Reply.SendPhotoAsync(new InputFileStream(picture, "score.jpg"),
            ScoreCardService.Caption(player.Id!.Value, player.Username!, play.Score, play.Beatmap, beatmapset, scoreHelper,
                LocalizationMessageHelper.LastScoreEndedAgo(language, play.Score.EndedAt!.Value), mode));
    }
}

/// <summary>/lastpassed in a chat that chose pictures in /start: the same with the passed scores only.</summary>
public sealed class OsuLastPassedPictureCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper,
    ILogger<OsuLastCommand> logger, PlayEvaluator playEvaluator, BeatmapLookup beatmapLookup, PlayerLookup playerLookup,
    ScoreCardService scoreCards, ScoreListCardService listCards)
    : OsuLastPictureCommand(osuApiV2, scoreHelper, cachingHelper, logger, playEvaluator, beatmapLookup, playerLookup,
        scoreCards, listCards, onlyPassed: true);
