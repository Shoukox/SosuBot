using Microsoft.Extensions.DependencyInjection;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Beatmaps;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public class OsuScoreCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper, BeatmapLookup beatmapLookup, PlayerLookup playerLookup) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/score", "/s"];
    public static readonly string Description = "[beatmap_link или beatmap_id] ваши рекорды на карте";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;
    private readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    protected readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly CachingHelper _cachingHelper = cachingHelper;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        await Context.Reply.WaitAsync();

        (BeatmapRequest beatmapRequest, IReadOnlyList<string> playerParameters) =
            Context.Update.ToBeatmapRequest(OsuCommandArguments.GetParameters(Context.Update.Text!));
        BeatmapLookupResult beatmapResult = await beatmapLookup.FindAsync(beatmapRequest, Context.CancellationToken);
        if (beatmapResult.Beatmap is not { } foundBeatmap)
        {
            await Context.Reply.SendAsync(beatmapResult.ErrorText(language, UsageText(language)));
            return;
        }

        int beatmapId = foundBeatmap.Id!.Value;
        BeatmapsetExtended? beatmapset = beatmapResult.Beatmapset;

        // The link is out of the way, so a mode such as "mode=taiko" can be told from the player.
        OsuCommandArguments.Parsed? playerArguments = OsuCommandArguments.Parse(playerParameters);
        if (playerArguments is null)
        {
            await Context.Reply.SendAsync(UsageText(language));
            return;
        }

        // A reply here points at the beatmap, not at the player.
        PlayerLookupResult lookup = await playerLookup.FindAsync(
            Context.Update.ToPlayerRequest(OsuCommandArguments.JoinUsername(playerArguments.Parameters),
                playerArguments.Playmode, replyPicksPlayer: false),
            Context.CancellationToken);
        if (lookup.Player is not { } player)
        {
            await Context.Reply.SendAsync(lookup.ErrorText(language, language.error_userNotSetHimself));
            return;
        }

        Playmode playmode = lookup.Mode;
        var areScoresFromOtherRuleset = false;
        Playmode? beatmapPlaymode = null;

        GetUserBeatmapScoresResponse? scoresResponse = await _osuApiV2.Beatmaps.GetUserBeatmapScores(beatmapId,
            player.Id!.Value,
            new GetUserBeatmapScoresQueryParameters { Ruleset = playmode.ToRuleset() });

        if (scoresResponse?.Scores?.Length == 0)
        {
            areScoresFromOtherRuleset = true;
            scoresResponse = await _osuApiV2.Beatmaps.GetUserBeatmapScores(beatmapId,
                player.Id!.Value,
                new GetUserBeatmapScoresQueryParameters()); // Ruleset defaults to beatmaps ruleset
        }

        if (scoresResponse is null)
        {
            await Context.Reply.SendAsync(await NoRecordsAsync() + $"\n{language.score_noLeaderboardNoOnlineScores}");
            return;
        }

        if (areScoresFromOtherRuleset && scoresResponse.Scores!.Length != 0)
            beatmapPlaymode = Modes.FromId(foundBeatmap.ModeInt) ?? beatmapPlaymode;

        Score[] scores = ScorePages.BestPerMods(scoresResponse.Scores!);

        if (scores.Length == 0)
        {
            await Context.Reply.SendAsync(await NoRecordsAsync());
            return;
        }

        BeatmapExtended beatmap = foundBeatmap;
        beatmapset ??= await _cachingHelper.GetOrCacheBeatmapset(beatmap.BeatmapsetId!.Value, _osuApiV2);
        await beatmapLookup.RememberAsync(Context.Update.Chat.Id, beatmapId, Context.CancellationToken);

        await SendScoresAsync(language, player, scores, beatmap, beatmapset!,
            beatmapPlaymode ?? playmode);

        // «No records on <beatmap> for <player>», each a link, so it is clear which beatmap was looked at.
        async Task<string> NoRecordsAsync()
        {
            beatmapset ??= await _cachingHelper.GetOrCacheBeatmapset(foundBeatmap.BeatmapsetId!.Value, _osuApiV2);
            string beatmapName = $"{beatmapset?.Title} [{foundBeatmap.Version}]".EncodeHtml()!;
            string beatmapUrl = foundBeatmap.Url ?? $"{OsuConstants.BaseBeatmapUrl}{beatmapId}";
            return language.score_noRecords.Fill([
                $"<a href=\"{beatmapUrl}\">{beatmapName}</a>",
                UserHelper.GetUserProfileUrlWrappedInUsernameString(player.Id!.Value, player.Username.EncodeHtml()!)
            ]);
        }
    }

    /// <summary>The hint shown when the command is used without a beatmap it can find.</summary>
    protected virtual string UsageText(ILocalization language) => language.command_score_usage;

    /// <summary>
    /// Shows the player's scores on the beatmap, the highest first and one for each set of mods, in pages of
    /// <see cref="ScorePages.PageSize" /> with buttons that turn the page.
    /// </summary>
    protected virtual async Task SendScoresAsync(ILocalization language, UserExtend player,
        Score[] scores, BeatmapExtended beatmap, BeatmapsetExtended beatmapset, Playmode currentPlaymode)
    {
        string text = ScorePages.Text(language, player.Id!.Value, player.Username!, scores, beatmap,
            beatmapset, currentPlaymode, page: 0);
        await Context.Reply.SendAsync(text, ScorePages.Keyboard(0, scores.Length, beatmap.Id!.Value, player.Id!.Value,
            currentPlaymode, player.Username!));
    }
}

