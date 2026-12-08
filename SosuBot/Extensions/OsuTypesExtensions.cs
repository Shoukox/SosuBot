using osu.Game.Rulesets.Catch.Mods;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko.Mods;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Helpers;
using SosuBot.PerformanceCalculator;
using Mod = osu.Game.Rulesets.Mods.Mod;

namespace SosuBot.Extensions;

public static class OsuTypesExtensions
{
    public static readonly Mod[] AllOsuMods = typeof(OsuModNoFail).Assembly.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
        .Where(t => typeof(Mod).IsAssignableFrom(t))
        .Where(t => t.Name.StartsWith("OsuMod"))
        .Select(t => (Mod)Activator.CreateInstance(t)!)
        .ToArray();

    public static readonly Mod[] AllManiaMods = typeof(ManiaModNoFail).Assembly.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
        .Where(t => typeof(Mod).IsAssignableFrom(t))
        .Where(t => t.Name.StartsWith("ManiaMod"))
        .Select(t => (Mod)Activator.CreateInstance(t)!)
        .ToArray();

    public static readonly Mod[] AllTaikoMods = typeof(TaikoModNoFail).Assembly.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
        .Where(t => typeof(Mod).IsAssignableFrom(t))
        .Where(t => t.Name.StartsWith("TaikoMod"))
        .Select(t => (Mod)Activator.CreateInstance(t)!)
        .ToArray();

    public static readonly Mod[] AllCatchMods = typeof(CatchModNoFail).Assembly.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
        .Where(t => typeof(Mod).IsAssignableFrom(t))
        .Where(t => t.Name.StartsWith("CatchMod"))
        .Select(t => (Mod)Activator.CreateInstance(t)!)
        .ToArray();

    public static readonly Mod[] AllMods = typeof(ModNoFail).Assembly.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
        .Where(t => typeof(Mod).IsAssignableFrom(t))
        .Where(t => t.Name.StartsWith("Mod"))
        .Select(t => (Mod)Activator.CreateInstance(t)!)
        .ToArray();

    public static Mod[] ToOsuMods(this OsuApi.BanchoV2.Models.Mod[] mods, Playmode playmode)
    {
        var osuMods = new List<Mod>();
        foreach (OsuApi.BanchoV2.Models.Mod mod in mods)
        {
            Mod[] rulesetMods = playmode switch
            {
                Playmode.Osu => AllOsuMods,
                Playmode.Taiko => AllTaikoMods,
                Playmode.Mania => AllManiaMods,
                Playmode.Catch => AllCatchMods,
                _ => throw new NotImplementedException()
            };
            Mod? foundMod =
                rulesetMods.FirstOrDefault(m =>
                    m.Acronym.Equals(mod.Acronym, StringComparison.InvariantCultureIgnoreCase));

            if (foundMod == null)
            {
                foundMod = AllMods.FirstOrDefault(m =>
                    m.Acronym.Equals(mod.Acronym, StringComparison.InvariantCultureIgnoreCase));
            }

            if (foundMod == null)
            {
                osuMods.Add(new ModIdk());
                continue;
            }

            Type modType = foundMod.GetType();
            var osuMod = Activator.CreateInstance(modType) as Mod;
            if (osuMod is not null)
                OsuModSettingsHelper.Apply(mod.Settings, osuMod);

            if (osuMod is not null)
                osuMods.Add(osuMod);
        }

        return osuMods.ToArray();
    }

    /// <summary>The speed of the first rate-changing mod (DT, NC, HT, DC with their custom speeds), otherwise 1.</summary>
    public static double GetClockRate(this IEnumerable<Mod>? mods)
    {
        double? rate = mods?
            .OfType<ModRateAdjust>()
            .Select(mod => (double?)mod.SpeedChange.Value)
            .FirstOrDefault();

        return rate is > 0 && double.IsFinite(rate.Value) ? rate.Value : 1;
    }

    /// <summary>
    /// The maximum combo of the score's beatmap as the score's client counts it, worked out by osu! itself
    /// (<see cref="osu.Game.Scoring.ScoreInfoExtensions.GetMaximumAchievableCombo" />) from the score's
    /// <c>maximum_statistics</c>, with no request for the beatmap. For an osu!stable score that includes
    /// <c>legacy_combo_increase</c> and equals the website's <c>max_combo</c>; in osu!lazer a mania long note gives
    /// exactly 2 combo, so a lazer mania score can have a lower maximum. <c>null</c> without maximum statistics.
    /// </summary>
    public static int? BeatmapMaxCombo(this Score score)
    {
        if (score.MaximumStatistics is not { } maximum)
            return null;

        int combo = osu.Game.Scoring.ScoreInfoExtensions.GetMaximumAchievableCombo(
            new osu.Game.Scoring.ScoreInfo { MaximumStatistics = maximum.ToStatistics() });
        return combo > 0 ? combo : null;
    }

    /// <summary>The score's combo and, when known, the beatmap's maximum for it: «412x/1262», the text adds the last x.</summary>
    public static string ComboOutOfMaximum(this Score score) =>
        score.BeatmapMaxCombo() is { } maximum ? $"{score.MaxCombo}x/{maximum}" : $"{score.MaxCombo}";

    public static int CalculateSumOfHitResults(this Score score, Playmode playmode)
    {
        int sum = score.Statistics!.Perfect
               + score.Statistics.Great
               + score.Statistics.Good
               + score.Statistics.Ok
               + score.Statistics.Meh
               + score.Statistics.Miss;
        return sum;
    }
    /// <summary>
    /// How much of the beatmap the score got through, 0–100: all of it for a pass, otherwise its hit results out of the
    /// beatmap's objects; <c>null</c> when the score has no statistics or the beatmap no object counts.
    /// </summary>
    public static double? CompletionPercent(this Score score, BeatmapExtended beatmap, Playmode playmode)
    {
        if (score.Passed == true)
            return 100;

        int? objects = beatmap.CountCircles + beatmap.CountSliders + beatmap.CountSpinners;
        return score.Statistics is not null && objects is > 0
            ? Math.Clamp((double)score.CalculateSumOfHitResults(playmode) / objects.Value * 100, 0, 100)
            : null;
    }

    public static int CalculateObjectsAmount(this BeatmapExtended beatmapExtended)
    {
        return beatmapExtended.CountCircles!.Value + beatmapExtended.CountSliders!.Value +
               beatmapExtended.CountSpinners!.Value;
    }
}
