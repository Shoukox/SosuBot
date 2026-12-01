using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Callbacks;

/// <summary>The page buttons under the text answer of /score: the page is fetched again and replaces the message.</summary>
public sealed class OsuScoreCallback(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper)
    : CommandBase<CallbackQuery>
{
    public static readonly string Command = ScorePages.CallbackCommand;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        if (ScorePages.Parse(Context.Update.Data) is not { } request ||
            await cachingHelper.GetOrCacheBeatmap(request.BeatmapId, osuApiV2) is not { } beatmap ||
            await cachingHelper.GetOrCacheBeatmapset(beatmap.BeatmapsetId!.Value, osuApiV2) is not { } beatmapset)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        GetUserBeatmapScoresResponse? response = await osuApiV2.Beatmaps.GetUserBeatmapScores(request.BeatmapId,
            request.PlayerId, new GetUserBeatmapScoresQueryParameters { Ruleset = request.Playmode.ToRuleset() });
        Score[] scores = ScorePages.BestPerMods(response?.Scores ?? []);
        if (scores.Length == 0)
        {
            await Context.Reply.AnswerAsync(language.error_noRecords);
            return;
        }

        await Context.Reply.SendAsync(
            ScorePages.Text(language, request.PlayerId, request.PlayerName, scores, beatmap, beatmapset,
                request.Playmode, request.Page),
            ScorePages.Keyboard(request.Page, scores.Length, request.BeatmapId, request.PlayerId, request.Playmode,
                request.PlayerName));
        await Context.Reply.AnswerAsync();
    }
}
