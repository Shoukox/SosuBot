using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Taiko;
using osu.Game.Utils;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using GameMod = osu.Game.Rulesets.Mods.Mod;

namespace SosuBot.Calculators;

/// <summary>
///     A beatmap's attributes as osu! shows them with mods on: difficulty mods (HR, EZ, DA and the rulesets' own)
///     and the rate (DT, HT, custom speeds). Worked out by osu!'s rulesets themselves, the way song select does.
/// </summary>
/// <param name="Rate">How much faster than normal the beatmap plays.</param>
public sealed record ModdedBeatmap(
    double CircleSize,
    double ApproachRate,
    double OverallDifficulty,
    double DrainRate,
    double Bpm,
    int LengthSeconds,
    int HitLengthSeconds,
    double Rate)
{
    /// <param name="beatmap">The beatmap as the osu! API describes it; converts keep the original's values.</param>
    /// <param name="mode">The mode it is played in, which may be a convert.</param>
    /// <param name="mods">The mods of that mode; Classic and other mods without effect are fine.</param>
    public static ModdedBeatmap Of(BeatmapExtended beatmap, Playmode mode, IReadOnlyList<GameMod> mods)
    {
        var original = new BeatmapDifficulty
        {
            CircleSize = beatmap.CS ?? 5,
            ApproachRate = beatmap.AR ?? 5,
            OverallDifficulty = beatmap.Accuracy ?? 5,
            DrainRate = beatmap.Drain ?? 5
        };
        Playmode beatmapMode = Modes.FromId(beatmap.ModeInt) ?? mode;
        // The ruleset of the file: mania works out a convert's key count from it and the object counts.
        var info = new BeatmapInfo(OsuRulesets.Of(beatmapMode).RulesetInfo, original, new BeatmapMetadata())
        {
            TotalObjectCount = (beatmap.CountCircles ?? 0) + (beatmap.CountSliders ?? 0) + (beatmap.CountSpinners ?? 0),
            EndTimeObjectCount = (beatmap.CountSliders ?? 0) + (beatmap.CountSpinners ?? 0)
        };

        BeatmapDifficulty adjusted = OsuRulesets.Of(mode).GetAdjustedDisplayDifficulty(info, mods.ToArray());
        double rate = ModUtils.CalculateRateWithMods(mods);
        return new ModdedBeatmap(
            adjusted.CircleSize,
            adjusted.ApproachRate,
            adjusted.OverallDifficulty,
            adjusted.DrainRate,
            (beatmap.BPM ?? 0) * rate,
            (int)Math.Round((beatmap.TotalLength ?? 0) / rate),
            (int)Math.Round((beatmap.HitLength ?? 0) / rate),
            rate);
    }
}
