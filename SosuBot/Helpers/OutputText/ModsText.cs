using osu.Game.Rulesets.Mods;
using ApiMod = OsuApi.BanchoV2.Models.Mod;
using GameMod = osu.Game.Rulesets.Mods.Mod;

namespace SosuBot.Helpers.OutputText;

/// <summary>
/// How the bot writes a play's mods: acronyms in the play's order, a custom setting right after its mod
/// (<c>DT(1.2x)</c>), and <c>NM</c> when there are none. Classic (CL) is never written: it is the scoring system of
/// the play, not a mod a player picks, and it is shown as stable/lazer where that matters.
/// </summary>
public static class ModsText
{
    public const string NoMod = "NM";

    /// <summary>The acronyms, upper case, without Classic.</summary>
    public static string[] Acronyms(IEnumerable<ApiMod>? mods) =>
        (mods ?? []).Select(mod => mod.Acronym?.Trim().ToUpperInvariant())
            .OfType<string>()
            .Where(acronym => acronym is not ("" or "CL"))
            .ToArray();

    /// <summary>«HDDT(1.2x)» or «NM».</summary>
    public static string Of(IEnumerable<ApiMod>? mods)
    {
        string text = string.Concat((mods ?? [])
            .Where(mod => !IsClassic(mod.Acronym))
            .Select(mod => $"{mod.Acronym?.Trim().ToUpperInvariant()}{OsuModSettingsHelper.FormatForDisplay(mod.Settings)}"));
        return text.Length == 0 ? NoMod : text;
    }

    /// <summary>«HDDT(1.2x)» or «NM» for osu!'s own mod objects (<c>/calc</c>, a beatmap link).</summary>
    public static string Of(IEnumerable<GameMod>? mods)
    {
        string text = string.Concat((mods ?? [])
            .Where(mod => mod is not ModClassic)
            .Select(mod => mod.Acronym.ToUpperInvariant() + RateText(mod)));
        return text.Length == 0 ? NoMod : text;
    }

    /// <summary>Whether a score from the API was scored as osu!stable scores it (Classic among its mods).</summary>
    public static bool ScoredOnStable(IEnumerable<ApiMod>? mods) => (mods ?? []).Any(mod => IsClassic(mod.Acronym));

    private static bool IsClassic(string? acronym) => string.Equals(acronym?.Trim(), "CL", StringComparison.OrdinalIgnoreCase);

    // Only a custom speed is worth writing: DT and HT already say 1.5x and 0.75x.
    private static string RateText(GameMod mod) =>
        mod is ModRateAdjust rate && !rate.SpeedChange.IsDefault
            ? $"({rate.SpeedChange.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}x)"
            : string.Empty;
}
