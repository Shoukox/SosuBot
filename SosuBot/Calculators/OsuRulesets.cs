using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Taiko;
using SosuBot.Database.Models;

namespace SosuBot.Calculators;

/// <summary>osu!'s own ruleset object for a mode: the one place the bot creates them.</summary>
public static class OsuRulesets
{
    public static Ruleset Of(Playmode mode) => mode switch
    {
        Playmode.Osu => new OsuRuleset(),
        Playmode.Taiko => new TaikoRuleset(),
        Playmode.Catch => new CatchRuleset(),
        Playmode.Mania => new ManiaRuleset(),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode.")
    };
}
