using Microsoft.Extensions.Logging;
using osu.Game.Rulesets.Scoring;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Replays;
using Telegram.Bot;
using Telegram.Bot.Types;
using GameMod = osu.Game.Rulesets.Mods.Mod;
using OnlineScore = OsuApi.BanchoV2.Models.Score;

namespace SosuBot.Services;

/// <summary>
/// Answers a replay file sent to a chat with a card of the play: the player, a link to the beatmap, a picture with
/// the map and the score (<see cref="ReplayCardGenerator" />), and a hint that /render turns it into a video.
/// </summary>
public sealed class ReplayCardService(
    BanchoApiV2 osuApi,
    CachingHelper cachingHelper,
    PlayEvaluator evaluator,
    OsuProfileImageService imageService,
    ReplayCardGenerator generator,
    ILogger<ReplayCardService> logger)
{
    public static bool IsReplayFile(Document? document) =>
        document?.FileName?.EndsWith(".osr", StringComparison.OrdinalIgnoreCase) == true;

    public async Task SendAsync(ITelegramBotClient bot, Message message, ILocalization language,
        CancellationToken cancellationToken)
    {
        Document document = message.Document!;
        if (document.FileSize > ReplayFile.MaximumBytes)
            return;

        ReplayReadResult read;
        try
        {
            read = ReplayFile.Read(await DownloadAsync(bot, document, cancellationToken));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            read = new ReplayReadResult(null, "the file could not be downloaded", exception);
        }

        if (read.Replay is not { } replay)
        {
            logger.LogInformation(read.Exception, "A sent .osr file could not be read: {Problem}", read.Problem);
            await message.ReplyAsync(bot, language.replayCard_invalid);
            return;
        }

        LookupBeatmapResponse? lookup = await osuApi.Beatmaps.LookupBeatmap(new LookupBeatmapQueryParameters
            { Checksum = replay.BeatmapChecksum });
        if (lookup?.BeatmapExtended is not { Id: { } beatmapId } beatmap)
        {
            await message.ReplyAsync(bot, language.replayCard_beatmapNotFound.Fill([Escape(replay.PlayerName)]));
            return;
        }

        BeatmapsetExtended? beatmapset = beatmap.BeatmapsetId is { } setId
            ? await cachingHelper.GetOrCacheBeatmapset(setId, osuApi)
            : null;
        string title = $"{beatmapset?.Artist} - {beatmapset?.Title} [{beatmap.Version}]";
        string caption = language.replayCard_caption.Fill([
            $"https://osu.ppy.sh/users/{Uri.EscapeDataString(replay.PlayerName ?? "")}",
            Escape(replay.PlayerName),
            $"https://osu.ppy.sh/b/{beatmapId}",
            Escape(title)
        ]);

        try
        {
            ReplayCardData card = await BuildCardAsync(replay, beatmap, beatmapset, cancellationToken);
            await using MemoryStream picture = generator.Generate(card);
            await message.ReplyPhotoAsync(bot, InputFile.FromStream(picture, "replay.png"), caption);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The card is a nicety: without it the player still gets the beatmap and the /render hint.
            logger.LogWarning(exception, "Could not draw the replay card for beatmap {BeatmapId}", beatmapId);
            await message.ReplyAsync(bot, caption);
        }
    }

    private async Task<ReplayCardData> BuildCardAsync(ReplayFile replay, BeatmapExtended beatmap,
        BeatmapsetExtended? beatmapset, CancellationToken cancellationToken)
    {
        Playmode mode = replay.Mode;
        ReplayFullResult? serverResult = replay.FullResult is null
            ? await FindFullResultAsync(replay, beatmap.Id!.Value, cancellationToken)
            : null;
        GameMod[] mods = (replay.FullResult ?? serverResult)?.Mods ?? replay.CalculationMods;

        Task<byte[]?> cover = beatmapset?.Id is { } setId
            ? imageService.DownloadBeatmapCoverAsync(setId, cancellationToken)
            : Task.FromResult<byte[]?>(null);

        PlayEvaluation evaluation = await evaluator.EvaluateAsync(replay.ToPlay(serverResult), beatmap, cancellationToken);

        ModdedBeatmap modded = ModdedBeatmap.Of(beatmap, mode, mods);

        return new ReplayCardData
        {
            Title = beatmapset?.Title ?? "",
            Artist = beatmapset?.Artist ?? "",
            DifficultyName = beatmap.Version ?? "",
            Mapper = beatmapset?.Creator ?? "",
            Status = beatmap.Status ?? "",
            Mode = (OsuGameMode)mode,
            Background = await cover,
            LengthSeconds = modded.LengthSeconds,
            MaxCombo = evaluation.MaxCombo ?? beatmap.MaxCombo ?? 0,
            Bpm = modded.Bpm,
            CircleSize = modded.CircleSize,
            ApproachRate = modded.ApproachRate,
            Drain = modded.DrainRate,
            OverallDifficulty = modded.OverallDifficulty,
            StarRating = evaluation.StarRating ?? beatmap.DifficultyRating ?? 0,
            // A replay osu! has the full result of carries its mods with their settings; a stable one only acronyms.
            Mods = replay.FullResult is not null || serverResult is not null
                ? ModBadges.Of(mods)
                : ModBadges.Of(replay.Mods, mode),
            Score = replay.Score,
            MaxScore = evaluation.MaxScore,
            // A stable replay does not say it failed; the evaluation tells by the hit results.
            Rank = evaluation.Passed ? replay.Rank : "F",
            AccuracyPercent = (evaluation.Accuracy ?? replay.LegacyAccuracy) * 100,
            Combo = replay.Combo,
            Pp = evaluation.Pp,
            FullComboPp = evaluation.IfFcPp,
            PerfectPp = evaluation.SsPp,
            Hits = Calculators.Hits.Labelled(replay.Statistics, replay.Mode)
        };
    }

    /// <summary>
    /// The legacy counts of a replay leave out slider ends and ticks, so pp from them alone drifts from the website.
    /// For a replay without the full result in the file the osu! servers know it by the score's id.
    /// </summary>
    private async Task<ReplayFullResult?> FindFullResultAsync(ReplayFile replay, int beatmapId,
        CancellationToken cancellationToken)
    {
        if (replay.OnlineId is not > 0)
            return null;

        try
        {
            OnlineScore? onlineScore = await osuApi.MakeRequestAsync<OnlineScore>(
                $"{BanchoApiV2.ApiMainFunctionsBaseAddress.TrimEnd('/')}/scores/{replay.Mode.ToRuleset()}/{replay.OnlineId}",
                HttpMethod.Get, cancellationToken: cancellationToken);
            return onlineScore is null ? null : replay.MatchOnlineScore(onlineScore, beatmapId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Without the full result the card still works, with pp estimated from the legacy counts.
            logger.LogInformation(exception, "Could not get the full result of a replay on beatmap {BeatmapId}", beatmapId);
            return null;
        }
    }




    private static async Task<byte[]> DownloadAsync(ITelegramBotClient bot, Document document,
        CancellationToken cancellationToken)
    {
        await using MemoryStream stream = await bot.DownloadDocumentAsync(document, cancellationToken);
        return stream.ToArray();
    }

    private static string Escape(string? text) => (text ?? "").EncodeHtml() ?? "";
}
