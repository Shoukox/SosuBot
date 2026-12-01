using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Beatmaps.HttpIO;
using SosuBot.Database.Models;
using SosuBot.Shared;
using ApiMod = OsuApi.BanchoV2.Models.Mod;

namespace SosuBot.Calculators;

/// <summary>
/// The star rating and maximum combo of a beatmap with mods as the website gives them, for where the bot does not
/// evaluate the play itself (<see cref="PlayEvaluator" /> gives both too). Always asks in the play's mode: a converted
/// beatmap has another rating than the original.
/// </summary>
public static class OsuStarRatings
{
    public readonly record struct Rating(double? Stars, int? MaxCombo);

    /// <summary>
    /// The rating, or an empty one when osu! cannot rate these mods (it answers 422) or does not answer at all. The
    /// caller picks its own fallback.
    /// </summary>
    public static async Task<Rating> GetAsync(BanchoApiV2 osuApi, int beatmapId, Playmode mode, IEnumerable<ApiMod>? mods,
        ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            GetBeatmapAttributesResponse? response = await osuApi.Beatmaps.GetBeatmapAttributes(beatmapId,
                new GetBeatmapAttributesRequest { Ruleset = mode.ToRuleset(), Mods = (mods ?? []).ToArray() },
                cancellationToken);
            return new Rating(response?.DifficultyAttributes?.StarRating,
                response?.DifficultyAttributes?.MaxCombo is > 0 and var combo ? combo : null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (exception is HttpRequestException http && OsuApiErrors.IsUnprocessable(http))
                logger.LogDebug("osu! cannot rate beatmap {BeatmapId} with these mods", beatmapId);
            else
                logger.LogWarning(exception, "No star rating with mods for beatmap {BeatmapId}", beatmapId);
            return default;
        }
    }
}
