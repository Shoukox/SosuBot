using SosuBot.Helpers.OutputText;
using SosuBot.Graphics;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using OsuApi;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Graphics.Models;
using SosuBot.Helpers;

namespace SosuBot.Services;

public sealed class PostVideoArtifactService(
    BanchoApiV2 osuApi,
    CachingHelper cachingHelper,
    VideoPreviewService videoPreviewService,
    ILogger<PostVideoArtifactService> logger)
{
    public const string VideoFileName = "video.mp4", TitleFileName = "title.txt",
        DescriptionFileName = "description.txt", PreviewFileName = "preview.png";

    /// <summary>Where /postvideo keeps the video of a score and everything made for it.</summary>
    public static string DirectoryOf(long scoreId) => Path.Combine(AppContext.BaseDirectory, "videos", "postvideo",
        scoreId.ToString(CultureInfo.InvariantCulture));

    public async Task<PostVideoArtifacts> GenerateAsync(
        long scoreId,
        Score score,
        string outputDirectory,
        string skinName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(score);
        Directory.CreateDirectory(outputDirectory);

        int beatmapId = score.BeatmapId ?? score.Beatmap?.Id
            ?? throw new InvalidOperationException("The score does not contain a beatmap id.");
        BeatmapExtended beatmap = await cachingHelper.GetOrCacheBeatmap(beatmapId, osuApi, cancellationToken)
            ?? throw new InvalidOperationException($"Beatmap {beatmapId} was not found.");

        int beatmapsetId = beatmap.BeatmapsetId ?? score.Beatmapset?.Id
            ?? throw new InvalidOperationException("The score does not contain a beatmapset id.");
        BeatmapsetExtended beatmapset = await cachingHelper.GetOrCacheBeatmapset(beatmapsetId, osuApi)
            .WaitAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Beatmapset {beatmapsetId} was not found.");

        UserExtend? scoreUser = null;
        if (score.UserId is { } scoreUserId)
        {
            scoreUser = (await osuApi.Users.GetUser(
                scoreUserId.ToString(CultureInfo.InvariantCulture),
                new GetUserQueryParameters(),
                cancellationToken: cancellationToken))?.UserExtend;
        }

        string username = CleanOneLine(scoreUser?.Username ?? score.User?.Username ?? "unknown");
        string beatmapTitle = CleanOneLine(beatmapset.Title ?? "Unknown map");
        string difficultyName = CleanOneLine(beatmap.Version ?? "Unknown difficulty");
        string mapper = CleanOneLine(beatmapset.Creator ?? "unknown");
        string mapUrl = $"{OsuConstants.BaseBeatmapUrl}{beatmapId}";
        string scoreUrl = $"{OsuConstants.BaseScoreUrl}{scoreId}";
        string mapperUrl = beatmapset.UserId is { } mapperId
            ? $"{OsuConstants.BaseUsersUrl}{mapperId}"
            : $"{OsuConstants.BaseUsersUrl}{Uri.EscapeDataString(mapper)}";
        string userUrl = scoreUser?.Id is { } userId
            ? $"{OsuConstants.BaseUsersUrl}{userId}"
            : score.UserId is { } profileScoreUserId
                ? $"{OsuConstants.BaseUsersUrl}{profileScoreUserId}"
                : OsuConstants.HomePageUrl;

        Playmode scoreMode = Modes.FromId(score.RulesetId) ?? Modes.FromOsu(beatmap.Mode, beatmap.ModeInt) ?? Playmode.Osu;
        OsuStarRatings.Rating rating = await OsuStarRatings.GetAsync(osuApi, beatmapId, scoreMode, score.Mods, logger,
            cancellationToken);
        double starRating = rating.Stars
                             ?? score.Beatmap?.DifficultyRating
                             ?? beatmap.DifficultyRating
                             ?? 0;

        string title = BuildTitle(score, beatmap, beatmapTitle, difficultyName, username, starRating);
        string description = BuildDescription(
            score,
            beatmap,
            beatmapset,
            mapUrl,
            mapperUrl,
            mapper,
            userUrl,
            scoreUrl,
            username,
            starRating,
            skinName);

        string titlePath = Path.Combine(outputDirectory, TitleFileName);
        string descriptionPath = Path.Combine(outputDirectory, DescriptionFileName);
        await File.WriteAllTextAsync(titlePath, title, cancellationToken);
        await File.WriteAllTextAsync(descriptionPath, description, cancellationToken);

        string? previewPath = null;
        try
        {
            ScorePreviewText previewText = new(
            [new ScorePreviewTextRun(title, "#FFFFFF", 0.25f)]);
            VideoPreviewGenerationResult preview = await videoPreviewService.GenerateAsync(
                scoreId,
                previewText,
                cancellationToken);
            if (preview.Image is not null)
            {
                previewPath = Path.Combine(outputDirectory, PreviewFileName);
                await File.WriteAllBytesAsync(previewPath, preview.Image, cancellationToken);
            }
            else
            {
                logger.LogWarning("Could not generate a preview for postvideo score {ScoreId}: {Failure}",
                    scoreId, preview.Failure);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not generate a preview for postvideo score {ScoreId}", scoreId);
        }

        return new PostVideoArtifacts(outputDirectory, titlePath, descriptionPath, previewPath, title, description);
    }

    private static string BuildTitle(
        Score score,
        BeatmapExtended beatmap,
        string beatmapTitle,
        string difficultyName,
        string username,
        double starRating)
    {
        Playmode mode = Modes.FromId(score.RulesetId) ?? Modes.FromOsu(beatmap.Mode, beatmap.ModeInt) ?? Playmode.Osu;
        string modePrefix = mode == Playmode.Osu ? string.Empty : $"[{mode.ToGamemode()}] ";
        string result = score.IsPerfectCombo == true
            ? "FC"
            : $"{score.Statistics?.Miss ?? 0} misses";
        string pp = score.Pp is { } ppValue
            ? Math.Round(ppValue).ToString("0", CultureInfo.InvariantCulture)
            : "0";

        return $"{modePrefix}{ScoreFormat.Stars(starRating)} ⭐ {username} | " +
               $"{beatmapTitle} [{difficultyName}] {ScoreFormat.AccuracyOfFraction(score.Accuracy ?? 0)}% " +
               $"{result} | {pp}pp";
    }

    private static string BuildDescription(
        Score score,
        BeatmapExtended beatmap,
        BeatmapsetExtended beatmapset,
        string mapUrl,
        string mapperUrl,
        string mapper,
        string userUrl,
        string scoreUrl,
        string username,
        double starRating,
        string skinName)
    {
        // Acronyms only: «hddt» makes a hashtag, «hddt(1.2x)» would not.
        string mods = ModsText.Acronyms(score.Mods) is { Length: > 0 } acronyms ? string.Concat(acronyms) : ModsText.NoMod;
        // The numbers with the score's mods, like the star rating next to them.
        var mode = Modes.FromId(score.RulesetId) ?? Modes.FromId(beatmap.ModeInt) ?? Playmode.Osu;
        ModdedBeatmap modded = ModdedBeatmap.Of(beatmap, mode, (score.Mods ?? []).ToOsuMods(mode));
        double bpm = modded.Bpm;
        string playerTag = new(username.Where(char.IsLetterOrDigit).ToArray());
        if (playerTag.Length == 0)
            playerTag = "osu";

        var output = new StringBuilder();
        output.AppendLine("👇🇺🇿 uzOSU! community 🇺🇿👇");
        output.AppendLine($"Telegram channel - {PostVideoConstants.CommunityChannelUrl}");
        output.AppendLine($"Telegram chat - {PostVideoConstants.CommunityChatUrl}");
        output.AppendLine();
        output.AppendLine("//🎶Beatmap info🎶");
        output.AppendLine($"Map link: {mapUrl}");
        output.AppendLine($"Mapper: {mapperUrl} ({mapper})");
        output.AppendLine($"⭐{ScoreFormat.Stars(starRating)} | " +
                          $"{bpm.ToString("0.##", CultureInfo.InvariantCulture)}bpm | " +
                          $"AR: {FormatValue(modded.ApproachRate)} | CS: {FormatValue(modded.CircleSize)} | " +
                          $"OD: {FormatValue(modded.OverallDifficulty)} | HP: {FormatValue(modded.DrainRate)}");
        output.AppendLine();
        output.AppendLine("//👤Player info👤");
        output.AppendLine($"Profile: {userUrl}");
        output.AppendLine($"Score: {scoreUrl}");
        output.AppendLine();
        output.AppendLine("//Useful links");
        output.AppendLine($"Skin used in replay: {CleanOneLine(skinName)}");
        output.AppendLine($"osu! related telegram bot: {PostVideoConstants.RelatedBotMention}");
        output.AppendLine();
        output.AppendLine($"osu! is a free to play online rhythm game, which you can use as a rhythm trainer online with lots of gameplay music! {OsuConstants.HomePageUrl}");
        output.AppendLine();
        output.AppendLine($"#osu #uzosu #{playerTag} #ru #en #english #russian #uzbekistan #uzbek #osugame #{mods.ToLowerInvariant()}");
        return output.ToString();
    }

    private static string FormatValue(double? value) =>
        value?.ToString("0.0", CultureInfo.InvariantCulture) ?? "—";

    private static string CleanOneLine(string value) =>
        value.ReplaceLineEndings(" ").Trim();
}

public sealed record PostVideoArtifacts(
    string DirectoryPath,
    string TitlePath,
    string DescriptionPath,
    string? PreviewPath,
    string Title,
    string Description);
