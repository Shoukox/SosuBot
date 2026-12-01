using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using SosuBot.Helpers;
using SosuBot.PerformanceCalculator;
using System.Globalization;
using System.Text;
using OfficialOsuDifficultyAttributes = osu.Game.Rulesets.Osu.Difficulty.OsuDifficultyAttributes;

namespace SosuBot.Services;

public sealed class OsuCardService
{
    private const int MaximumParallelCalculations = 4;

    private readonly BanchoApiV2 _osuApi;
    private readonly BeatmapsService _beatmapsService;
    private readonly CachingHelper _cachingHelper;
    private readonly ProfileCardGenerator _cardGenerator;
    private readonly PlayerSkillCalculator _skillCalculator;
    private readonly PlayEvaluator _playEvaluator;
    private readonly OsuProfileImageService _profileImages;
    private readonly ILogger<OsuCardService> _logger;

    public OsuCardService(
        BanchoApiV2 osuApi,
        BeatmapsService beatmapsService,
        CachingHelper cachingHelper,
        ProfileCardGenerator cardGenerator,
        PlayerSkillCalculator skillCalculator,
        PlayEvaluator playEvaluator,
        OsuProfileImageService profileImages,
        ILogger<OsuCardService> logger)
    {
        _osuApi = osuApi;
        _beatmapsService = beatmapsService;
        _cachingHelper = cachingHelper;
        _cardGenerator = cardGenerator;
        _skillCalculator = skillCalculator;
        _playEvaluator = playEvaluator;
        _profileImages = profileImages;
        _logger = logger;
    }

    public async Task<OsuCardGenerationResult> GenerateAsync(UserExtend user, Playmode playmode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.Id is null || string.IsNullOrWhiteSpace(user.Username))
            return OsuCardGenerationResult.CalculationFailed();

        GetUserScoresResponse? response = await _osuApi.Users.GetUserScores(
            user.Id.Value,
            ScoreType.Best,
            new GetUserScoreQueryParameters
            {
                Limit = PlayerSkillCalculator.MaximumScoreCount,
                Mode = playmode.ToRuleset(),
                IncludeFails = 0
            },
            cancellationToken);

        Score[] scores = response?.Scores.Take(PlayerSkillCalculator.MaximumScoreCount).ToArray() ?? [];
        if (scores.Length == 0)
            return OsuCardGenerationResult.NoScores();

        using SemaphoreSlim semaphore = new(MaximumParallelCalculations);
        Task<PlayerScoreSkillInput?>[] calculations = scores
            .Select(score => CreateSkillInputWithLimitAsync(score, playmode, semaphore, cancellationToken))
            .ToArray();
        PlayerScoreSkillInput[] inputs = (await Task.WhenAll(calculations))
            .OfType<PlayerScoreSkillInput>()
            .ToArray();

        if (inputs.Length == 0)
            return OsuCardGenerationResult.CalculationFailed(scores.Length);

        PlayerSkills skills = _skillCalculator.Calculate(inputs);

        byte[]? avatar = await _profileImages.DownloadAvatarAsync(user, cancellationToken);
        using MemoryStream image = _cardGenerator.Generate(new ProfileCardData
        {
            Username = user.Username,
            PlayerId = user.Id.Value,
            Mode = (OsuGameMode)(int)playmode,
            Skills = skills,
            Avatar = avatar
        });

        return OsuCardGenerationResult.Success(image.ToArray(), skills, scores.Length);
    }

    private async Task<PlayerScoreSkillInput?> CreateSkillInputWithLimitAsync(Score score, Playmode playmode,
        SemaphoreSlim semaphore, CancellationToken cancellationToken)
    {
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            if (score.BeatmapId is null || score.Accuracy is null || score.MaxCombo is null)
                return null;

            // rosu-pp still rates long beatmaps the official calculator leaves to this fallback.
            double? evaluatedStarRating = null;
            try
            {
                // The normal path is completely independent of CachingHelper and osu! API
                // beatmap metadata: BeatmapsService reads the local .osu cache first, then
                // downloads and stores the file when it is missing.
                (PlayerScoreSkillInput? cachedInput, double? starRating) = await CreateCachedSkillInputAsync(score,
                    playmode, cancellationToken);
                if (cachedInput is not null)
                    return cachedInput;
                evaluatedStarRating = starRating;

                _logger.LogDebug(
                    "Official local calculation returned no result for beatmap {BeatmapId}; using API metadata fallback",
                    score.BeatmapId);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogDebug(exception,
                    "Could not load or calculate beatmap {BeatmapId} locally; using API metadata fallback",
                    score.BeatmapId);
            }

            return await CreateApiMetadataFallbackSkillInputAsync(score, playmode, evaluatedStarRating,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not calculate card skill for beatmap {BeatmapId}", score.BeatmapId);
            return null;
        }
        finally
        {
            semaphore.Release();
        }
    }

    /// <returns>The skill input, or none and the star rating the evaluation found anyway.</returns>
    private async Task<(PlayerScoreSkillInput? Input, double? StarRating)> CreateCachedSkillInputAsync(Score score,
        Playmode playmode, CancellationToken cancellationToken)
    {
        if (score.BeatmapId is null || score.Accuracy is null || score.MaxCombo is null)
            return (null, null);

        BeatmapFileValues fileValues;
        await using (Stream beatmap = await _beatmapsService.DownloadOrCacheBeatmapAsync(score.BeatmapId.Value,
                         score.Beatmap?.Checksum, cancellationToken))
            fileValues = ReadBeatmapValues(beatmap);

        // The score's own beatmap object has no object counts; the file has them, which keeps long beatmaps off the
        // official calculator without asking the osu! API.
        var beatmapInfo = new BeatmapExtended
        {
            Id = score.BeatmapId,
            Checksum = score.Beatmap?.Checksum,
            MaxCombo = score.Beatmap?.MaxCombo,
            ModeInt = fileValues.Mode,
            CountCircles = fileValues.TotalObjectCount - fileValues.SliderCount,
            CountSliders = fileValues.SliderCount,
            CountSpinners = 0,
            CS = fileValues.CircleSize,
            AR = fileValues.ApproachRate,
            Accuracy = fileValues.OverallDifficulty,
            Drain = fileValues.DrainRate
        };
        PlayEvaluation evaluation = await _playEvaluator.EvaluateAsync(Play.FromScore(score, playmode), beatmapInfo,
            cancellationToken);
        // Skills need the official difficulty attributes; for long beatmaps the API metadata fallback takes over.
        PPCalculationResult? calculation = evaluation.Official;

        if (calculation is null)
            return (null, evaluation.StarRating);

        var difficulty = calculation.DifficultyAttributes;
        int playableObjectCount = Math.Max(calculation.BeatmapHitObjectsCount, fileValues.TotalObjectCount);
        int sliderCount = GetSliderCount(playmode, difficulty, fileValues, playableObjectCount);
        int hitCircleCount = Math.Max(playableObjectCount - sliderCount, 0);
        double speedChangeFactor = calculation.SpeedChangeFactor > 0 &&
                                   double.IsFinite(calculation.SpeedChangeFactor)
            ? calculation.SpeedChangeFactor
            : 1;
        // The calculator's AR and OD are before the rate; skills read them as the player sees them.
        ModdedBeatmap modded = ModdedBeatmap.Of(beatmapInfo, playmode, (score.Mods ?? []).ToOsuMods(playmode));

        double aimDifficulty = 0;
        double speedDifficulty = 0;
        double speedNoteCount = GetDensityNoteCount(playmode, difficulty, fileValues, playableObjectCount);
        if (difficulty is OfficialOsuDifficultyAttributes osuDifficulty)
        {
            aimDifficulty = osuDifficulty.AimDifficulty;
            speedDifficulty = osuDifficulty.SpeedDifficulty;
            speedNoteCount = osuDifficulty.SpeedNoteCount;
            hitCircleCount = Math.Max(osuDifficulty.HitCircleCount, 0);
            sliderCount = Math.Max(osuDifficulty.SliderCount, 0);
        }

        return (new PlayerScoreSkillInput
        {
            Mode = (OsuGameMode)(int)playmode,
            StarRating = difficulty.StarRating,
            AccuracyPercent = score.Accuracy.Value * 100,
            Bpm = fileValues.AverageBpm * speedChangeFactor,
            CircleSize = modded.CircleSize,
            ApproachRate = modded.ApproachRate,
            OverallDifficulty = modded.OverallDifficulty,
            DrainRate = modded.DrainRate,
            Combo = score.MaxCombo.Value,
            MaximumCombo = calculation.BeatmapMaxCombo,
            HitCircleCount = hitCircleCount,
            SliderCount = sliderCount,
            HitLength = (int)(fileValues.HitLength / speedChangeFactor),
            // These fields are mode-neutral legacy DTO slots. Only osu!standard
            // exposes genuine Aim/Speed values; other rulesets use their own
            // DifficultyAttributes and a file-derived note count for density.
            AimDifficulty = aimDifficulty,
            SpeedDifficulty = speedDifficulty,
            SpeedNoteCount = speedNoteCount,
            Mods = GetModAcronyms(score)
        }, difficulty.StarRating);
    }

    private async Task<PlayerScoreSkillInput?> CreateApiMetadataFallbackSkillInputAsync(Score score, Playmode playmode,
        double? evaluatedStarRating, CancellationToken cancellationToken)
    {
        if (score.BeatmapId is null || score.Accuracy is null || score.MaxCombo is null)
            return null;

        // This is deliberately a last-resort fallback. A cache hit here is local,
        // while a cache miss causes CachingHelper to request beatmap metadata from osu! API.
        BeatmapExtended? beatmap = await _cachingHelper.GetOrCacheBeatmap(score.BeatmapId.Value, _osuApi,
            cancellationToken);
        if (beatmap is null)
            return null;

        ModdedBeatmap values = ModdedBeatmap.Of(beatmap, playmode, (score.Mods ?? []).ToOsuMods(playmode));
        double starRating = evaluatedStarRating ?? await StarRatingWithModsAsync(score, beatmap, cancellationToken);
        return new PlayerScoreSkillInput
        {
            Mode = (OsuGameMode)(int)playmode,
            StarRating = starRating,
            AccuracyPercent = score.Accuracy.Value * 100,
            Bpm = values.Bpm,
            CircleSize = values.CircleSize,
            ApproachRate = values.ApproachRate,
            OverallDifficulty = values.OverallDifficulty,
            DrainRate = values.DrainRate,
            Combo = score.MaxCombo.Value,
            MaximumCombo = beatmap.MaxCombo ?? Math.Max(score.MaxCombo.Value, 1),
            HitCircleCount = beatmap.CountCircles ?? 0,
            SliderCount = beatmap.CountSliders ?? 0,
            HitLength = values.HitLengthSeconds,
            // ПРИБЛИЗИТЕЛЬНО: нет данных о паттерне/синкопации в DTO; taiko
            // per-mode values are unavailable, so no genuine Rhythm metric is calculated.
            AimDifficulty = 0,
            SpeedDifficulty = 0,
            SpeedNoteCount = 0,
            Mods = GetModAcronyms(score)
        };
    }

    /// <summary>The star rating with the score's mods in the score's mode; the beatmap's own when osu! does not answer.</summary>
    private async Task<double> StarRatingWithModsAsync(Score score, BeatmapExtended beatmap,
        CancellationToken cancellationToken)
    {
        Playmode mode = Modes.FromId(score.RulesetId) ?? Modes.FromOsu(beatmap.Mode, beatmap.ModeInt) ?? Playmode.Osu;
        OsuStarRatings.Rating rating = await OsuStarRatings.GetAsync(_osuApi, beatmap.Id!.Value, mode, score.Mods,
            _logger, cancellationToken);
        return rating.Stars ?? score.Beatmap?.DifficultyRating ?? beatmap.DifficultyRating ?? 0;
    }

    private static string[] GetModAcronyms(Score score) => Helpers.OutputText.ModsText.Acronyms(score.Mods);

    private static int GetSliderCount(Playmode playmode,
        osu.Game.Rulesets.Difficulty.DifficultyAttributes difficulty, BeatmapFileValues fileValues,
        int playableObjectCount)
    {
        int sliderCount = playmode switch
        {
            Playmode.Osu when difficulty is OfficialOsuDifficultyAttributes osuDifficulty => osuDifficulty.SliderCount,
            Playmode.Mania => fileValues.LongNoteCount,
            _ => fileValues.SliderCount
        };

        return Math.Clamp(sliderCount, 0, Math.Max(playableObjectCount, 0));
    }

    private static double GetDensityNoteCount(Playmode playmode,
        osu.Game.Rulesets.Difficulty.DifficultyAttributes difficulty, BeatmapFileValues fileValues,
        int playableObjectCount)
    {
        if (playmode == Playmode.Osu && difficulty is OfficialOsuDifficultyAttributes osuDifficulty)
            return Math.Max(osuDifficulty.SpeedNoteCount, 0);

        // Taiko, catch and mania do not expose osu!standard's SpeedNoteCount.
        // Their PlayerScoreSkillInput currently has no dedicated mode-specific
        // density field, so use the playable note count as the neutral fallback.
        return Math.Max(playableObjectCount > 0 ? playableObjectCount : fileValues.TotalObjectCount, 0);
    }

    private static BeatmapFileValues ReadBeatmapValues(Stream beatmap)
    {
        if (!beatmap.CanSeek)
            throw new InvalidOperationException("The beatmap stream must be seekable to read metadata.");

        beatmap.Position = 0;
        using StreamReader reader = new(beatmap, Encoding.UTF8, detectEncodingFromByteOrderMarks: true,
            bufferSize: 4096, leaveOpen: true);
        bool timingPointsSection = false;
        bool hitObjectsSection = false;
        bool keyValueSection = false;
        var settings = new Dictionary<string, float>(StringComparer.Ordinal);
        double bpmTotal = 0;
        int timingPointCount = 0;
        int sliderCount = 0;
        int longNoteCount = 0;
        int totalObjectCount = 0;
        double firstObjectTime = double.PositiveInfinity;
        double lastObjectEndTime = double.NegativeInfinity;

        while (reader.ReadLine() is { } line)
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith('['))
            {
                timingPointsSection = trimmed.Equals("[TimingPoints]", StringComparison.Ordinal);
                hitObjectsSection = trimmed.Equals("[HitObjects]", StringComparison.Ordinal);
                keyValueSection = trimmed is "[General]" or "[Difficulty]";
                continue;
            }

            if (trimmed.Length == 0 || trimmed.StartsWith("//", StringComparison.Ordinal))
                continue;

            if (keyValueSection)
            {
                // "Mode: 0", "CircleSize:4": the difficulty settings ModdedBeatmap applies the mods to.
                int colon = trimmed.IndexOf(':');
                if (colon > 0 && float.TryParse(trimmed[(colon + 1)..].Trim(), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out float setting))
                    settings[trimmed[..colon].Trim()] = setting;
                continue;
            }

            if (timingPointsSection)
            {
                string[] timingValues = trimmed.Split(',');
                if (timingValues.Length >= 2
                    && double.TryParse(timingValues[1], NumberStyles.Float, CultureInfo.InvariantCulture,
                        out double millisecondsPerBeat)
                    && millisecondsPerBeat > 0)
                {
                    bpmTotal += 60_000 / millisecondsPerBeat;
                    timingPointCount++;
                }
            }

            if (!hitObjectsSection)
                continue;

            string[] values = trimmed.Split(',');
            if (values.Length < 4
                || !double.TryParse(values[2], NumberStyles.Float, CultureInfo.InvariantCulture,
                    out double startTime)
                || !int.TryParse(values[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int type)
                || (type & (1 | 2 | 8 | 128)) == 0)
                continue;

            totalObjectCount++;
            if ((type & 2) != 0)
                sliderCount++;
            if ((type & 128) != 0)
                longNoteCount++;

            double endTime = startTime;
            if ((type & 8) != 0 && values.Length > 5)
            {
                // Spinner end time.
                double.TryParse(values[5], NumberStyles.Float, CultureInfo.InvariantCulture, out endTime);
            }
            else if ((type & 128) != 0 && values.Length > 5)
            {
                // Mania hold end time is the first value before the ':' separator.
                string holdEndTime = values[5].Split(':', 2)[0];
                double.TryParse(holdEndTime, NumberStyles.Float, CultureInfo.InvariantCulture, out endTime);
            }

            firstObjectTime = Math.Min(firstObjectTime, startTime);
            lastObjectEndTime = Math.Max(lastObjectEndTime, endTime);
        }

        beatmap.Position = 0;
        double averageBpm = timingPointCount == 0
            ? 0
            : Math.Floor(bpmTotal / timingPointCount + 0.5);
        int hitLength = !double.IsFinite(firstObjectTime) || !double.IsFinite(lastObjectEndTime)
            ? 0
            : Math.Max(0, (int)Math.Ceiling((lastObjectEndTime - firstObjectTime) / 1000));

        float Setting(string key, float fallback) => settings.GetValueOrDefault(key, fallback);
        float overallDifficulty = Setting("OverallDifficulty", 5);
        return new BeatmapFileValues(
            AverageBpm: averageBpm,
            HitLength: hitLength,
            SliderCount: sliderCount,
            LongNoteCount: longNoteCount,
            TotalObjectCount: totalObjectCount,
            Mode: (int)Setting("Mode", 0),
            CircleSize: Setting("CircleSize", 5),
            // Old beatmaps have no ApproachRate; osu! takes the OverallDifficulty then.
            ApproachRate: Setting("ApproachRate", overallDifficulty),
            OverallDifficulty: overallDifficulty,
            DrainRate: Setting("HPDrainRate", 5));
    }

    private sealed record BeatmapFileValues(
        double AverageBpm,
        int HitLength,
        int SliderCount,
        int LongNoteCount,
        int TotalObjectCount,
        int Mode,
        float CircleSize,
        float ApproachRate,
        float OverallDifficulty,
        float DrainRate);
}

public sealed record OsuCardGenerationResult(
    byte[]? Image,
    PlayerSkills? Skills,
    int RequestedScores,
    OsuCardGenerationFailure Failure)
{
    public static OsuCardGenerationResult Success(byte[] image, PlayerSkills skills, int requestedScores) =>
        new(image, skills, requestedScores, OsuCardGenerationFailure.None);

    public static OsuCardGenerationResult NoScores() =>
        new(null, null, 0, OsuCardGenerationFailure.NoScores);

    public static OsuCardGenerationResult CalculationFailed(int requestedScores = 0) =>
        new(null, null, requestedScores, OsuCardGenerationFailure.CalculationFailed);
}

public enum OsuCardGenerationFailure
{
    None,
    NoScores,
    CalculationFailed
}
