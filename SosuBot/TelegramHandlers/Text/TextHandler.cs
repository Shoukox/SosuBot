using osu.Game.Rulesets.Mods;
using SosuBot.Graphics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using Serilog.Parsing;
using SosuBot.Beatmaps;
using SosuBot.Calculators;
using SosuBot.Configuration;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.PerformanceCalculator;
using SosuBot.Players;
using SosuBot.Helpers.OutputText;
using SosuBot.Services;
using SosuBot.Services.Ai;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.TelegramHandlers.Text;

public sealed class TextHandler(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper, ICommandRateLimits rateLimits, BeatmapsService beatmapsService, BotContext database, ILogger<TextHandler> logger, PlayEvaluator playEvaluator, AiChatResponder aiChatResponder, BeatmapLookup beatmapLookup, IOptions<BotConfiguration> botConfig, IOsuPlayerDirectory osuPlayers, ScoreCardService scoreCards, UserProfileCardService profileCards, BeatmapCardService beatmapCards) : CommandBase<Message>
{
    private readonly BotConfiguration _botConfig = botConfig.Value;
    private readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    private readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly CachingHelper _cachingHelper = cachingHelper;
    private readonly BeatmapsService _beatmapsService = beatmapsService;
    private readonly BotContext _database = database;
    private readonly ILogger<TextHandler> _logger = logger;
    private readonly PlayEvaluator _playEvaluator = playEvaluator;
    private readonly AiChatResponder _aiChatResponder = aiChatResponder;

    public override async Task ExecuteAsync()
    {
        // A message can hold several links and each gets its own answer, so this handler does not use Context.Reply.
        if (Context.Update.IsForwardedFrom(_botConfig.Id)) return;
        if (await TryLinkNicknameFromStartAsync()) return;
        if (await TryAnswerAsAiAsync()) return;

        ILocalization language = Context.GetLocalization();
        await HandleBeatmapLink(language);
        await HandleUserProfileLink(language);
        await HandleScoreLink(language);
    }

    /// <summary>
    /// The answer to the nickname question of /start: linked like /set. When osu! has no such player, the question is
    /// asked again so the next reply is recognised too.
    /// </summary>
    private async Task<bool> TryLinkNicknameFromStartAsync()
    {
        if (!StartOnboarding.IsNicknameAnswer(Context.Update, _botConfig.Id) || Context.Update.From is not { } from)
            return false;

        ILocalization language = Context.GetLocalization();
        PlayerLink? link = await PlayerLinking.LinkAsync(_database, osuPlayers, from.Id, Context.Update.Text!,
            Context.CancellationToken);
        if (link is null)
        {
            await Context.Update.ReplyAsync(Context.BotClient, language.error_userNotFound);
            await Context.BotClient.SendMessage(Context.Update.Chat.Id, language.start_nicknameQuestion,
                replyMarkup: StartOnboarding.NicknameReplyMarkup(language), cancellationToken: Context.CancellationToken);
            return true;
        }

        await Context.Update.ReplyAsync(Context.BotClient, $"{link.Text(language)}\n\n{language.start_done}");
        return true;
    }

    /// <summary>
    /// Messages to the AI persona: in private chats, replies to the bot, @mentions and messages starting with her
    /// name. Only admins and the creator talk to her; for everyone else the bot behaves as before.
    /// </summary>
    private async Task<bool> TryAnswerAsAiAsync()
    {
        List<string> links = Context.Update.GetAllLinks().ToList();
        bool hasOsuLink = BeatmapLink.FirstIn(links) is not null ||
                          OsuHelper.ParseOsuScoreLink(links, out _) is not null ||
                          OsuHelper.ParseOsuUserLink(links, out _) is not null;
        string? prompt = AiTriggers.Detect(Context.Update, _botConfig.Username, _botConfig.Id, hasOsuLink);
        if (prompt is null)
            return false;

        // Without access the message is handled like any other text.
        return await _aiChatResponder.RespondAsync(Context.BotClient, Context.Update, prompt, _database,
            Context.CancellationToken) != AiResponseOutcome.Denied;
    }

    private async Task HandleScoreLink(ILocalization language)
    {
        if (OsuHelper.ParseOsuScoreLink(Context.Update.GetAllLinks(), out long? scoreId) == null) return;
        if (!await IsAllowedAsync()) return;

        Score? score = await _osuApiV2.Scores.GetScore(scoreId!.Value);
        if (score == null) return;

        BeatmapExtended? beatmap = await _cachingHelper.GetOrCacheBeatmap(score.BeatmapId!.Value, _osuApiV2);
        if (beatmap is null) return;

        BeatmapsetExtended? beatmapset = await _cachingHelper.GetOrCacheBeatmapset(beatmap.BeatmapsetId.Value, _osuApiV2);
        if (beatmapset is null) return;

        Playmode currentPlaymode = Modes.FromId(score.RulesetId) ?? Modes.FromId(beatmap.ModeInt) ?? Playmode.Osu;

        if (await PicturesWantedAsync())
        {
            await using MemoryStream picture = await scoreCards.GenerateAsync(score, beatmap, currentPlaymode,
                Context.CancellationToken);
            string caption = ScoreCardService.Caption(score.UserId ?? 0, score.User?.Username ?? "", score, beatmap,
                beatmapset, _scoreHelper);
            await Context.Update.ReplyPhotoAsync(Context.BotClient, new InputFileStream(picture, "score.jpg"), caption);
            return;
        }

        string textToSend = ScoreText.Of(language, score, currentPlaymode, beatmap, beatmapset);

        if (score.HasReplay == true)
        {
            textToSend += language.score_replayAvailable;
        }

        await Context.Update.ReplyAsync(Context.BotClient, textToSend);
    }

    private async Task HandleUserProfileLink(ILocalization language)
    {
        if (OsuHelper.ParseOsuUserLink(Context.Update.GetAllLinks(), out var userId) == null) return;
        if (!await IsAllowedAsync()) return;

        UserExtend? user = (await _osuApiV2.Users.GetUser($"{userId}", new GetUserQueryParameters()))?.UserExtend;
        if (user == null) return;

        Playmode playmode = Modes.Parse(user.Playmode) ?? Playmode.Osu;
        UserProfileDifferenceTexts profileDifferenceTexts =
            await UserHelper.CompareWithLastViewAsync(_database, user, playmode);

        if (await PicturesWantedAsync())
        {
            await using MemoryStream picture = await profileCards.GenerateAsync(user, playmode, profileDifferenceTexts,
                Context.CancellationToken);
            await Context.Update.ReplyPhotoAsync(Context.BotClient, new InputFileStream(picture, "profile.png"),
                UserProfileWidget.BuildCaption(user, playmode, _scoreHelper),
                replyMarkup: UserHelper.BuildUserPictureKeyboard(user.Id!.Value, playmode));
            return;
        }

        string textToSend = UserProfileText.Of(language, user, playmode, profileDifferenceTexts);

        await Context.Update.ReplyAsync(Context.BotClient, textToSend, replyMarkup: UserHelper.BuildUserModeKeyboard(user.Id!.Value));
    }

    private async Task HandleBeatmapLink(ILocalization language)
    {
        if (BeatmapLink.FirstIn(Context.Update.GetAllLinks()) is not { } beatmapLink) return;

        if (beatmapLink.SkipsCard)
        {
            _logger.LogInformation(language.text_beatmapLinkSkipLog, beatmapLink.Text);
            return;
        }

        if (!await IsAllowedAsync()) return;

        BeatmapLookupResult found = await beatmapLookup.FindAsync(
            new BeatmapRequest(Context.Update.Chat.Id, beatmapLink), Context.CancellationToken);
        if (found.Beatmap is not { } beatmap) return;
        int beatmapId = beatmap.Id!.Value;

        BeatmapsetExtended? beatmapset = found.Beatmapset ??
                                         await _cachingHelper.GetOrCacheBeatmapset(beatmap.BeatmapsetId!.Value, _osuApiV2);
        if (beatmapset == null) return;

        Playmode playmode = Modes.FromOsu(beatmap.Mode, beatmap.ModeInt) ?? Playmode.Osu;
        osu.Game.Rulesets.Mods.Mod classicMod = OsuHelper.GetClassicMode(playmode);

        osu.Game.Rulesets.Mods.Mod[] modsFromMessage = [];
        if (beatmapLink.Mods is { } modsText)
        {
            if (modsText.Length % 2 != 0) return;
            modsFromMessage = modsText.ToMods(playmode).Except([classicMod]).ToArray();
        }

        osu.Game.Rulesets.Mods.Mod[] lazerModsToApply = modsFromMessage.Distinct().ToArray();

        Task<PlayEvaluation> EvaluatePresetAsync(ScoringSystem scoringSystem, double accuracy) =>
            _playEvaluator.EvaluateAsync(Play.Hypothetical(playmode, lazerModsToApply, scoringSystem, accuracy), beatmap,
                Context.CancellationToken);

        // 99% and 98% plays in both scoring systems; each evaluation also carries the SS of its mods. osu!mania shows
        // only the SS.
        bool mania = playmode == Playmode.Mania;
        PlayEvaluation classic99 = await EvaluatePresetAsync(ScoringSystem.Stable, mania ? 1 : 0.99);
        PlayEvaluation lazer99 = await EvaluatePresetAsync(ScoringSystem.Lazer, mania ? 1 : 0.99);
        PlayEvaluation? classic98 = mania ? null : await EvaluatePresetAsync(ScoringSystem.Stable, 0.98);
        PlayEvaluation? lazer98 = mania ? null : await EvaluatePresetAsync(ScoringSystem.Lazer, 0.98);
        bool beatmapContainsTooManyHitObjects = lazer99.Outcome == PlayEvaluationOutcome.BeatmapTooLong;

        // As osu! shows them with these mods; long beatmaps get them too.
        ModdedBeatmap modded = ModdedBeatmap.Of(beatmap, playmode, lazerModsToApply);
        int totalLengthConsideringMods = modded.LengthSeconds;
        var duration = $"{totalLengthConsideringMods / 60}m{totalLengthConsideringMods % 60:00}s";
        var padLength = 9;

        string PresetText(double? accuracy, double defaultAccuracy, double? pp) =>
            $"{ScoreFormat.Accuracy((accuracy ?? defaultAccuracy / 100) * 100)}%".PadRight(padLength) + "| " +
            $"{ScoreFormat.Pp(pp)}pp\n";

        string classicSSText = PresetText(classic99.SsPp is null ? null : 1, 100, classic99.SsPp);
        string classic99Text = mania ? "" : PresetText(classic99.Accuracy, 99, classic99.Pp);
        string classic98Text = mania ? "" : PresetText(classic98?.Accuracy, 98, classic98?.Pp);
        string lazerSSText = PresetText(lazer99.SsPp is null ? null : 1, 100, lazer99.SsPp);
        string lazer99Text = mania ? "" : PresetText(lazer99.Accuracy, 99, lazer99.Pp);
        string lazer98Text = mania ? "" : PresetText(lazer98?.Accuracy, 98, lazer98?.Pp);

        double? difficultyRatingForGivenMods = lazer99.StarRating;
        if (difficultyRatingForGivenMods == null)
        {
            difficultyRatingForGivenMods = (await OsuStarRatings.GetAsync(_osuApiV2, beatmap.Id.Value, playmode,
                lazerModsToApply.Where(m => m is not ModClassic).Select(m => new OsuApi.BanchoV2.Models.Mod { Acronym = m.Acronym }),
                _logger, Context.CancellationToken)).Stars;
        }

        var textToSend = LocalizationMessageHelper.SendMapInfo(language,
            $"{playmode.ToGamemode()}",
            $"{ModsText.Of(lazerModsToApply)}",
            $"{beatmap.Version.EncodeHtml()}",
            $"{ScoreFormat.Stars(difficultyRatingForGivenMods)}",
            $"{duration}",
            $"{beatmapset.Creator}",
            $"{beatmap.Status}",
            $"{beatmap.Id}",
            $"{_scoreHelper.GetFormattedNumConsideringNull(modded.CircleSize, round: false, format: "N1")}",
            $"{_scoreHelper.GetFormattedNumConsideringNull(modded.ApproachRate, round: false, format: "N1")}",
            $"{_scoreHelper.GetFormattedNumConsideringNull(modded.DrainRate, round: false, format: "N1")}",
            $"{_scoreHelper.GetFormattedNumConsideringNull(modded.Bpm, round: false)}",
            classicSSText,
            classic99Text,
            classic98Text,
            lazerSSText,
            lazer99Text,
            lazer98Text
        );

        var ik = new InlineKeyboardMarkup(new InlineKeyboardButton(language.text_songPreviewButton) { CallbackData = $"songpreview {beatmapset.Id}" });

        if (await PicturesWantedAsync())
        {
            await using MemoryStream card = await beatmapCards.GenerateAsync(beatmap, beatmapset, playmode, modded,
                lazerModsToApply.Select(mod => mod.Acronym).ToArray(), difficultyRatingForGivenMods, lazer99.MaxCombo,
                BeatmapCardService.Presets(classic99, classic98, lazer99, lazer98), Context.CancellationToken);
            string caption =
                $"🗺 <a href=\"{beatmap.Url}\">{beatmapset.Artist.EncodeHtml()} - {beatmapset.Title.EncodeHtml()} [{beatmap.Version.EncodeHtml()}]</a>";
            if (beatmapContainsTooManyHitObjects)
                caption += $"\n{language.text_tooManyObjectsNoPp}";
            await Context.Update.ReplyPhotoAsync(Context.BotClient, new InputFileStream(card, "beatmap.png"), caption,
                replyMarkup: ik);
            await beatmapLookup.RememberAsync(Context.Update.Chat.Id, beatmapId, Context.CancellationToken);
            return;
        }

        if (beatmapContainsTooManyHitObjects)
            textToSend += $"\n{language.text_tooManyObjectsNoPp}";

        InputFile cover = await _cachingHelper.GetOrCacheBeatmapsetCover(beatmapset.Id!.Value);

        try
        {
            await Context.Update.ReplyPhotoAsync(Context.BotClient, cover, textToSend, replyMarkup: ik);
        }
        catch
        {
            await Context.Update.ReplyAsync(Context.BotClient, textToSend, replyMarkup: ik);
        }

        await beatmapLookup.RememberAsync(Context.Update.Chat.Id, beatmapId, Context.CancellationToken);
    }

    /// <summary>Whether this chat chose pictures in /start: link answers then come as cards, like the commands.</summary>
    private Task<bool> PicturesWantedAsync() =>
        _database.WantsPicturesAsync(Context.Update.Chat.Id, Context.CancellationToken);

    /// <summary>Link cards are limited like commands, but only when a link is there to answer.</summary>
    private Task<bool> IsAllowedAsync() =>
        rateLimits.IsAllowedAsync(RateLimiterFactory.RateLimitPolicy.Command, Context.Update.From!.Id);
}
