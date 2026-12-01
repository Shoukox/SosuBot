using SosuBot.Graphics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Beatmaps;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Calculators;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.PerformanceCalculator;
using SosuBot.Players;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using System.Globalization;
using System.Net;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public class OsuLastCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper, ILogger<OsuLastCommand> logger, PlayEvaluator playEvaluator, BeatmapLookup beatmapLookup, PlayerLookup playerLookup, bool onlyPassed = false, bool sendCover = false, bool richMessage = false) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/ll"];
    public static readonly string Description = "[osuname] [count] последние сыгранные игры";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;
    private readonly bool _onlyPassed = onlyPassed;
    private readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    private readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly CachingHelper _cachingHelper = cachingHelper;
    private readonly ILogger<OsuLastCommand> _logger = logger;
    private readonly PlayEvaluator _playEvaluator = playEvaluator;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        await Context.Reply.WaitAsync();

        string usage = _onlyPassed ? language.command_lastPassed_usage : language.last_usage;
        OsuCommandArguments.Parsed? parsedArguments = OsuCommandArguments.Parse(Context.Update.Text!);
        if (parsedArguments is null)
        {
            await Context.Reply.SendAsync(usage);
            return;
        }

        List<string> parameters = parsedArguments.Parameters.ToList();
        var limit = 1;

        if (parameters.Count > 0 && int.TryParse(parameters[^1], out int parsedLimit))
        {
            if (parsedLimit <= 0)
            {
                await Context.Reply.SendAsync(usage);
                return;
            }

            limit = parsedLimit;
            parameters.RemoveAt(parameters.Count - 1);
        }

        if (richMessage)
            limit = Math.Min(limit, RichLastScores.MaxScores);
        limit = Math.Min(limit, MaxScores);

        _logger.LogInformation("[/last] Get user from osu!api");
        PlayerLookupResult lookup = await playerLookup.FindAsync(
            Context.Update.ToPlayerRequest(OsuCommandArguments.JoinUsername(parameters), parsedArguments.Playmode),
            Context.CancellationToken);
        _logger.LogInformation("[/last] End of get user from osu!api");
        if (lookup.Player is not { } player)
        {
            await Context.Reply.SendAsync(lookup.ErrorText(language, usage));
            return;
        }

        string osuUsernameForLastScores = player.Username!;
        string ruleset = lookup.Mode.ToRuleset();

        _logger.LogInformation("[/last] Get user scores from osu!api");
        GetUserScoresResponse? lastScoresResponse = await _osuApiV2.Users.GetUserScores(player.Id!.Value,
            ScoreType.Recent,
            new GetUserScoreQueryParameters
            { IncludeFails = Convert.ToInt32(!_onlyPassed), Limit = limit, Mode = ruleset });
        _logger.LogInformation("[/last] End of get user scores from osu!api");
        if (lastScoresResponse!.Scores.Length == 0)
        {
            await Context.Reply.SendAsync(LocalizationMessageHelper.ErrorNoPreviousScores(language, lookup.Mode.ToGamemode()));
            return;
        }

        Score[] lastScores = lastScoresResponse.Scores;
        BeatmapExtended[] beatmaps = lastScores
            .Select(async score => await _cachingHelper.GetOrCacheBeatmap(score.Beatmap!.Id!.Value, _osuApiV2))
            .Select(t => t.Result).ToArray()!;

        if (await SendPictureAsync(language, player, lookup.Mode, lastScores, beatmaps))
            return;

        var textToSend =
            $"<b>{UserHelper.GetUserProfileUrlWrappedInUsernameString(player.Id!.Value, osuUsernameForLastScores)}</b> (<i>{lookup.Mode.ToGamemode()}</i>)\n\n";

        List<LastScoreEntry> entries = [];
        Playmode playmode = Modes.FromId(lastScores[0].RulesetId) ?? lookup.Mode;
        var beatmapsetIdOfFirstScore = beatmaps[0].BeatmapsetId!.Value;
        for (var i = 0; i <= lastScores.Length - 1; i++)
        {
            Score? score = await _cachingHelper.GetOrCacheScore(lastScores[i].Id!.Value, _osuApiV2);
            BeatmapExtended beatmap = beatmaps[i];

            var hitobjectsSum = beatmap.CountCircles + beatmap.CountSliders + beatmap.CountSpinners;
            OsuApi.BanchoV2.Models.Mod[] mods = score!.Mods ?? [];

            if (i == 0)
                await RememberAsync(beatmap);

            var passed = score.Passed!.Value;

            _logger.LogInformation("[/last] Calculating pp");
            PlayEvaluation evaluation = await _playEvaluator.EvaluateAsync(Play.FromScore(score, playmode), beatmap,
                Context.CancellationToken);
            _logger.LogInformation("[/last] End of calculating pp");
            bool beatmapContainsTooManyHitObjects = evaluation.Outcome == PlayEvaluationOutcome.BeatmapTooLong;

            string scoreRank = ScoreText.Grade(score);
            bool lastScoresContainsOnlyOneScore = lastScores.Length == 1;
            string counterText = lastScoresContainsOnlyOneScore ? "" : $"{i + 1}. ";
            string optionalNewLine = lastScoresContainsOnlyOneScore ? "\n" : "";
            double? scorePp = evaluation.Pp ?? score.Pp;
            if (scorePp is { } scorePpValue && double.IsNaN(scorePpValue)) scorePp = null;

            double? scorePpIfFc = evaluation.IfFcPp;
            double? accuracyIfFc = evaluation.IfFcAccuracy;
            int? beatmapMaxCombo = evaluation.IsEvaluated
                ? evaluation.MaxCombo
                : beatmap.ModeInt == (int)playmode ? beatmap.MaxCombo : null;

            // Calculate diff rating
            double? difficultyRating = evaluation.StarRating;
            if (difficultyRating == null)
            {
                OsuStarRatings.Rating rating = await OsuStarRatings.GetAsync(_osuApiV2, beatmap.Id!.Value, playmode, mods,
                    _logger, Context.CancellationToken);
                difficultyRating = rating.Stars;
                beatmapMaxCombo ??= rating.MaxCombo;
            }

            string scorePpText = ScoreFormat.Pp(scorePp);

            string scoreIfFcPpText =
                language.last_ppIfFc.Fill([ScoreFormat.Pp(scorePpIfFc), ScoreFormat.AccuracyOfFraction(accuracyIfFc)]);

            var scoreEndedMinutesAgoText = LocalizationMessageHelper.LastScoreEndedAgo(language, score.EndedAt!.Value);

            // A passed score has completed the map. For a fail, use the number
            // of hit results recorded in the score and the total object count
            // from the beatmap instead of estimating completion from combo.
            double? completion = passed
                ? 100
                : score.Statistics is not null && hitobjectsSum is > 0
                    ? Math.Clamp((double)score.CalculateSumOfHitResults(playmode) / hitobjectsSum.Value * 100, 0, 100)
                    : null;

            var entry = new LastScoreEntry(
                score.RankGlobal is > 0 and <= 2000 ? score.RankGlobal : null,
                scoreRank,
                beatmap.Id!.Value,
                beatmap.BeatmapsetId!.Value,
                $"{score.Beatmapset?.Title.EncodeHtml()}",
                $"{beatmap.Version.EncodeHtml()}",
                $"{beatmap.Status}",
                ScoreFormat.Stars(difficultyRating),
                ScoreText.HitsText(score, playmode),
                score.Statistics?.Miss ?? 0,
                ScoreFormat.AccuracyOfFraction(score.Accuracy),
                "+" + ModsText.Of(mods),
                score.MaxCombo,
                _scoreHelper.GetFormattedNumConsideringNull(beatmapMaxCombo, format: "F0"),
                scorePpText,
                scoreIfFcPpText,
                $"{OsuConstants.BaseScoreUrl}{score.Id!.Value}",
                scoreEndedMinutesAgoText,
                _scoreHelper.GetFormattedNumConsideringNull(completion, format: "N1"),
                beatmapContainsTooManyHitObjects);
            entries.Add(entry);

            string globalRankText = entry.GlobalRank is { } globalRank
                ? $"<b>{language.last_globalRank.Fill([$"{globalRank}"])}</b>\n"
                : "";

            textToSend += LocalizationMessageHelper.CommandLast(language,
                globalRankText,
                counterText,
                entry.RankText,
                $"{entry.BeatmapId}",
                entry.TitleHtml,
                entry.VersionHtml,
                entry.Status,
                entry.StarsText,
                entry.HitsText,
                $"{entry.Misses}",
                entry.AccuracyText,
                optionalNewLine,
                entry.ModsText,
                $"{entry.Combo}",
                entry.MaxComboText,
                entry.PpText,
                entry.IfFcText,
                ScoreText.Link(score.Id, "link"),
                entry.EndedAgoText,
                entry.CompletionText
            );

            if (lastScoresContainsOnlyOneScore)
            {
                if (score.HasReplay == true)
                {
                    textToSend += $"\n\n{language.score_replayAvailable}";
                }
            }

            if (beatmapContainsTooManyHitObjects)
                textToSend += $"\n{language.last_tooManyObjectsLimitedInfo}";

            textToSend += "\n\n";
        }

        if (richMessage)
        {
            string richHtml = RichLastScores.BuildHtml(
                language,
                player.Id!.Value,
                osuUsernameForLastScores.EncodeHtml()!,
                lookup.Mode.ToGamemode(),
                entries);
            await SendRichOrTextAsync(Context.Reply.Message!, richHtml, textToSend);
            return;
        }

        if (sendCover)
        {
            // Get beatmapset cover from cache
            InputFile cover = await _cachingHelper.GetOrCacheBeatmapsetCover(beatmapsetIdOfFirstScore);

            try
            {
                await Context.Reply.SendPhotoAsync(cover, textToSend);
            }
            catch
            {
                await Context.Reply.SendAsync(textToSend);
            }
        }
        else
        {
            await Context.Reply.SendAsync(textToSend);
        }
    }

    /// <summary>The chat's last beatmap is the one of the newest score.</summary>
    protected Task RememberAsync(BeatmapExtended beatmap) =>
        beatmapLookup.RememberAsync(Context.Update.Chat.Id, beatmap.Id!.Value, Context.CancellationToken);

    /// <summary>The most scores the answer shows.</summary>
    protected virtual int MaxScores => int.MaxValue;

    /// <summary>Answers with a picture instead of the text; <c>false</c> when this command answers with text.</summary>
    protected virtual Task<bool> SendPictureAsync(ILocalization language, UserExtend player, Playmode mode,
        Score[] scores, BeatmapExtended[] beatmaps) => Task.FromResult(false);

    /// <summary>
    ///     Turns the wait message into the rich message; if Telegram (or an outdated local Bot API server) refuses
    ///     that, posts it as a new reply instead, and as the last resort falls back to the regular /last text.
    /// </summary>
    private async Task SendRichOrTextAsync(Message waitMessage, string richHtml, string fallbackText)
    {
        var richMessage = new InputRichMessage { Html = richHtml };
        try
        {
            await Context.BotClient.EditMessageText(waitMessage.Chat.Id, waitMessage.Id, null!,
                richMessage: richMessage, cancellationToken: Context.CancellationToken);
            return;
        }
        catch (ApiRequestException exception) when (!exception.IsMessageNotModified())
        {
            _logger.LogDebug(exception, "[/lw] Could not edit the wait message into a rich message");
        }

        try
        {
            await Context.BotClient.SendRichMessage(waitMessage.Chat.Id, richMessage,
                replyParameters: new ReplyParameters { MessageId = Context.Update.MessageId },
                cancellationToken: Context.CancellationToken);
            await Context.BotClient.DeleteMessage(waitMessage.Chat.Id, waitMessage.Id, Context.CancellationToken);
        }
        catch (ApiRequestException exception)
        {
            _logger.LogWarning(exception, "[/lw] Failed to send the rich message; falling back to text");
            await Context.Reply.SendAsync(fallbackText);
        }
    }


}
