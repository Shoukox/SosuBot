using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using SosuBot.Helpers;

namespace SosuBot.Services;

/// <summary>
/// Draws the card a beatmap link is answered with in a chat that chose pictures: the beatmap with the link's mods and
/// the pp of a few accuracies (<see cref="BeatmapCardGenerator" />).
/// </summary>
public sealed class BeatmapCardService(CachingHelper cachingHelper, BeatmapCardGenerator generator)
{
    public async Task<MemoryStream> GenerateAsync(BeatmapExtended beatmap, BeatmapsetExtended beatmapset,
        Playmode mode, ModdedBeatmap modded, IReadOnlyList<ModBadge> mods, double? starRating, int? maxCombo,
        IReadOnlyList<PpPresetRow> presets, CancellationToken cancellationToken)
    {
        byte[]? cover = beatmapset.Id is { } setId
            ? await cachingHelper.GetOrCacheBeatmapCover(setId, cancellationToken)
            : null;

        return generator.Generate(new BeatmapCardData
        {
            Title = beatmapset.Title ?? "",
            Artist = beatmapset.Artist ?? "",
            DifficultyName = beatmap.Version ?? "",
            Mapper = beatmapset.Creator ?? "",
            Status = beatmap.Status ?? "",
            Mode = (OsuGameMode)mode,
            Background = cover,
            LengthSeconds = modded.LengthSeconds,
            MaxCombo = maxCombo ?? beatmap.MaxCombo ?? 0,
            Bpm = modded.Bpm,
            CircleSize = modded.CircleSize,
            ApproachRate = modded.ApproachRate,
            Drain = modded.DrainRate,
            OverallDifficulty = modded.OverallDifficulty,
            StarRating = starRating ?? beatmap.DifficultyRating ?? 0,
            Mods = mods,
            Presets = presets
        });
    }

    /// <summary>
    /// The rows of the card from the link's evaluations: SS, 99% and 98% in each scoring system, only SS in mania,
    /// like the text answer.
    /// </summary>
    public static IReadOnlyList<PpPresetRow> Presets(PlayEvaluation stable99, PlayEvaluation? stable98,
        PlayEvaluation lazer99, PlayEvaluation? lazer98)
    {
        PpPresetRow Row(string title, PlayEvaluation at99, PlayEvaluation? at98) => new(title,
        [
            new PpPreset(100, at99.SsPp),
            .. at98 is null
                ? Array.Empty<PpPreset>()
                : [new PpPreset((at99.Accuracy ?? 0.99) * 100, at99.Pp), new PpPreset((at98.Accuracy ?? 0.98) * 100, at98.Pp)]
        ]);

        return [Row("osu!stable", stable99, stable98), Row("osu!lazer", lazer99, lazer98)];
    }
}
