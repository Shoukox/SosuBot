using osu.Framework.Extensions.Color4Extensions;
using osu.Game.Graphics;
using osu.Game.Resources;
using osu.Game.Rulesets.Mods;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Graphics.Models;
using ApiMod = OsuApi.BanchoV2.Models.Mod;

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
        .Select(mod => Of(mod, mode))
        .ToArray();

    private static ModBadge Of(ApiMod mod, Playmode mode)
    {
        Mod osuMod = new[] { mod }.ToOsuMods(mode).Single();
        return new ModBadge(ModsText.Acronyms([mod]).Single(), Colours.ForModType(osuMod.Type).ToHex(),
            Icon(osuMod), osuMod.ExtendedIconInformation);
    }

    /// <summary>The icon osu! ships for the mod: its file is called after the mod's name, as in osu-web's <c>mod.less</c>.</summary>
    private static byte[]? Icon(Mod mod)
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
