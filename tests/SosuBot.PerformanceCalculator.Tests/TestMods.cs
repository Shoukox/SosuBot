using System.Text.Json;
using OsuApi.BanchoV2.Models;
using SosuBot.Database.Models;
using SosuBot.Graphics.Models;
using SosuBot.Helpers.OutputText;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>Mods for the pictures of tests, as the bot makes them: with osu!'s icons and colours.</summary>
internal static class TestMods
{
    /// <summary>«HD», or «DT:1.2» for a custom speed.</summary>
    public static ModBadge[] Badges(params string[] mods) => ModBadges.Of(mods.Select(mod =>
    {
        string[] parts = mod.Split(':');
        return new Mod
        {
            Acronym = parts[0],
            Settings = parts.Length < 2
                ? null
                : JsonSerializer.Deserialize<Settings>($$"""{"speed_change":{{parts[1]}}}""")
        };
    }), Playmode.Osu);
}
