using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using SosuBot.Database.Models;
using SosuBot.PerformanceCalculator;

namespace SosuBot.Calculators;

/// <summary>Turns a <see cref="Play" /> into the input rosu-pp takes for one calculation.</summary>
internal static class RosuRequests
{
    /// <summary>
    /// The legacy mod bitmask rosu-pp takes, plus the clock rate of a rate-changing mod (which carries custom speeds).
    /// Classic is not a mod for rosu-pp but the stable scoring system. <c>false</c> when a mod has no legacy bit.
    /// </summary>
    public static bool TryGetMods(Mod[] mods, out ulong bitmask, out double? clockRate)
    {
        clockRate = mods.OfType<ModRateAdjust>().FirstOrDefault()?.SpeedChange.Value;
        return PerformanceRequestMapper.TryGetRosuModBitmask(
            mods.Where(mod => mod is not ModClassic).Select(mod => mod.Acronym), out bitmask);
    }

    /// <summary>Whether the hit results describe the whole play rather than, say, only its misses.</summary>
    public static bool HasAllHitResults(Playmode mode, IReadOnlyDictionary<HitResult, int>? statistics) =>
        statistics is not null && statistics.ContainsKey(mode == Playmode.Mania ? HitResult.Perfect : HitResult.Great);

    public static PerformanceRequest Create(Play play, ulong mods, double? clockRate,
        IReadOnlyDictionary<HitResult, int>? statistics, double? accuracy, int? combo, bool passed, long? legacyTotalScore)
    {
        bool lazer = play.ScoringSystem == ScoringSystem.Lazer;
        int Count(HitResult result) => statistics?.GetValueOrDefault(result) ?? 0;

        var request = new PerformanceRequest
        {
            Mode = (GameMode)play.Mode,
            Mods = mods,
            ClockRate = clockRate,
            IsLazer = lazer,
            Combo = combo is >= 0 ? (uint)combo : null,
            Misses = (uint)Count(HitResult.Miss)
        };

        if (!HasAllHitResults(play.Mode, statistics))
            return request with { Accuracy = (accuracy ?? 1) * 100 };

        LegacyHits legacy = Hits.Legacy(statistics!, play.Mode);
        request = play.Mode switch
        {
            Playmode.Osu => request with
            {
                Count300 = (uint)Count(HitResult.Great),
                Count100 = (uint)Count(HitResult.Ok),
                Count50 = (uint)Count(HitResult.Meh),
                LargeTickHits = lazer ? (uint)Count(HitResult.LargeTickHit) : null,
                SmallTickHits = lazer ? (uint)Count(HitResult.SmallTickHit) : null,
                SliderEndHits = lazer ? (uint)Count(HitResult.SliderTailHit) : null,
                LegacyTotalScore = !lazer && legacyTotalScore is >= 0 and <= uint.MaxValue ? (uint)legacyTotalScore : null
            },
            Playmode.Taiko => request with
            {
                Count300 = (uint)Count(HitResult.Great),
                Count100 = (uint)Count(HitResult.Ok)
            },
            Playmode.Catch => request with
            {
                Count300 = (uint)legacy.Count300,
                Count100 = (uint)legacy.Count100,
                Count50 = (uint)legacy.Count50,
                CountKatu = (uint)legacy.CountKatu,
                Misses = (uint)legacy.Misses
            },
            _ => request with
            {
                CountGeki = (uint)legacy.CountGeki,
                Count300 = (uint)legacy.Count300,
                CountKatu = (uint)legacy.CountKatu,
                Count100 = (uint)legacy.Count100,
                Count50 = (uint)legacy.Count50
            }
        };

        if (!passed)
        {
            uint objects = (request.Count300 ?? 0) + (request.Count100 ?? 0) + (request.Count50 ?? 0) +
                           (request.CountGeki ?? 0) + (play.Mode == Playmode.Mania ? request.CountKatu ?? 0 : 0) +
                           request.Misses;
            request = request with { PassedObjects = objects };
        }

        return request;
    }
}
