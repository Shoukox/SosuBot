using osu.Game.Rulesets.Scoring;
using SosuBot.Database.Models;

namespace SosuBot.Calculators;

/// <summary>
/// The hit counts osu!stable shows on the results screen and keeps in a replay: 300, 100, 50, geki, katu and misses.
/// What each one means depends on the mode (in osu!catch the 100 is a droplet, in mania geki is the 320).
/// </summary>
public readonly record struct LegacyHits(int Count300, int Count100, int Count50, int CountGeki, int CountKatu, int Misses);

/// <summary>
/// The one table of hit results per mode: how osu!'s hit results (<see cref="HitResult" />, what the API and osu!lazer
/// use) map to the counts players know, and how those counts are labelled in text and on cards.
/// </summary>
public static class Hits
{
    /// <summary>The counts of a play from osu!'s hit results.</summary>
    public static LegacyHits Legacy(IReadOnlyDictionary<HitResult, int> hits, Playmode mode)
    {
        int Count(HitResult result) => hits.GetValueOrDefault(result);

        return mode switch
        {
            Playmode.Taiko => new LegacyHits(Count(HitResult.Great), Count(HitResult.Ok), 0, 0, 0, Count(HitResult.Miss)),
            // Droplets are large ticks and tiny droplets small ticks; a missed droplet breaks combo like a fruit.
            Playmode.Catch => new LegacyHits(Count(HitResult.Great), Count(HitResult.LargeTickHit),
                Count(HitResult.SmallTickHit), 0, Count(HitResult.SmallTickMiss),
                Count(HitResult.Miss) + Count(HitResult.LargeTickMiss)),
            Playmode.Mania => new LegacyHits(Count(HitResult.Great), Count(HitResult.Ok), Count(HitResult.Meh),
                Count(HitResult.Perfect), Count(HitResult.Good), Count(HitResult.Miss)),
            _ => new LegacyHits(Count(HitResult.Great), Count(HitResult.Ok), Count(HitResult.Meh), 0, 0,
                Count(HitResult.Miss))
        };
    }

    /// <summary>osu!'s hit results from the counts, the way osu! reads an osu!stable replay.</summary>
    public static Dictionary<HitResult, int> FromLegacy(LegacyHits hits, Playmode mode) => mode switch
    {
        Playmode.Taiko => new Dictionary<HitResult, int>
        {
            [HitResult.Great] = hits.Count300,
            [HitResult.Ok] = hits.Count100,
            [HitResult.Miss] = hits.Misses
        },
        Playmode.Catch => new Dictionary<HitResult, int>
        {
            [HitResult.Great] = hits.Count300,
            [HitResult.LargeTickHit] = hits.Count100,
            [HitResult.SmallTickHit] = hits.Count50,
            [HitResult.SmallTickMiss] = hits.CountKatu,
            [HitResult.Miss] = hits.Misses
        },
        Playmode.Mania => new Dictionary<HitResult, int>
        {
            [HitResult.Perfect] = hits.CountGeki,
            [HitResult.Great] = hits.Count300,
            [HitResult.Good] = hits.CountKatu,
            [HitResult.Ok] = hits.Count100,
            [HitResult.Meh] = hits.Count50,
            [HitResult.Miss] = hits.Misses
        },
        _ => new Dictionary<HitResult, int>
        {
            [HitResult.Great] = hits.Count300,
            [HitResult.Ok] = hits.Count100,
            [HitResult.Meh] = hits.Count50,
            [HitResult.Miss] = hits.Misses
        }
    };

    /// <summary>The counts as players read them in this mode, misses last: «300, 100, 50, Miss»; mania starts at 320.</summary>
    public static IReadOnlyList<(string Label, int Count)> Labelled(LegacyHits hits, Playmode mode) => mode switch
    {
        Playmode.Taiko => [("300", hits.Count300), ("100", hits.Count100), ("Miss", hits.Misses)],
        Playmode.Mania =>
        [
            ("320", hits.CountGeki), ("300", hits.Count300), ("200", hits.CountKatu),
            ("100", hits.Count100), ("50", hits.Count50), ("Miss", hits.Misses)
        ],
        _ => [("300", hits.Count300), ("100", hits.Count100), ("50", hits.Count50), ("Miss", hits.Misses)]
    };

    /// <summary>The counts without misses, highest first, as text shows them next to the misses: «2032/98/1».</summary>
    public static string Text(LegacyHits hits, Playmode mode) =>
        string.Join('/', Labelled(hits, mode).Where(hit => hit.Label != "Miss").Select(hit => hit.Count));

    /// <inheritdoc cref="Labelled(LegacyHits, Playmode)" />
    public static IReadOnlyList<(string Label, int Count)> Labelled(IReadOnlyDictionary<HitResult, int> hits, Playmode mode) =>
        Labelled(Legacy(hits, mode), mode);

    /// <inheritdoc cref="Text(LegacyHits, Playmode)" />
    public static string Text(IReadOnlyDictionary<HitResult, int> hits, Playmode mode) => Text(Legacy(hits, mode), mode);
}
