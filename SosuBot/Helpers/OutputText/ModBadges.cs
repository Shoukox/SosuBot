using osu.Framework.Extensions.Color4Extensions;
using osu.Game.Graphics;
using osu.Game.Resources;
using osu.Game.Rulesets.Mods;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Graphics.Models;
using ApiMod = OsuApi.BanchoV2.Models.Mod;
using GameMod = osu.Game.Rulesets.Mods.Mod;

namespace SosuBot.Helpers.OutputText;

/// <summary>
/// The mods of a score as osu! and its website draw them: the colour of the mod's type, the mod's icon and, next to it,
/// a custom speed. Which mods are shown is up to <see cref="ModsText" />.
/// </summary>
public static class ModBadges
{
    private static readonly OsuColour Colours = new();

    public static ModBadge[] Of(IEnumerable<ApiMod>? mods, Playmode mode) => (mods ?? [])
        .Where(mod => ModsText.Acronyms([mod]).Length > 0)
        .Select(mod => Of(new[] { mod }.ToOsuMods(mode).Single(), ModsText.Acronyms([mod]).Single()))
        .ToArray();

    /// <summary>The badges of osu!'s own mod objects (a beatmap link, a replay), Classic left out as in <see cref="ModsText" />.</summary>
    public static ModBadge[] Of(IEnumerable<GameMod>? mods) => (mods ?? [])
        .Where(mod => mod is not ModClassic)
        .Select(mod => Of(mod, mod.Acronym.ToUpperInvariant()))
        .ToArray();

    /// <summary>The badges of bare acronyms, such as those of a stable replay.</summary>
    public static ModBadge[] Of(IEnumerable<string> acronyms, Playmode mode) =>
        Of(acronyms.Select(acronym => new ApiMod { Acronym = acronym }), mode);

    private static ModBadge Of(GameMod mod, string acronym) => new(acronym, Colours.ForModType(mod.Type).ToHex(),
        Icon(mod), mod.ExtendedIconInformation, ((IMod)mod).HasNonDefaultSettings);

    /// <summary>The icon osu! ships for the mod: its file is called after the mod's name, as in osu-web's <c>mod.less</c>.</summary>
    private static byte[]? Icon(GameMod mod)
    {
        string name = mod.Name.Replace(' ', '-').ToLowerInvariant();
        using Stream? stream = OsuResources.ResourceAssembly
            .GetManifestResourceStream($"osu.Game.Resources.Textures.Icons.Mods.mod-{name}.png");
        if (stream is null)
            return null;

        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }
}
