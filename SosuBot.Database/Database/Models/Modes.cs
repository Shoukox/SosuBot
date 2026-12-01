using OsuApi.BanchoV2.Models;

namespace SosuBot.Database.Models;

/// <summary>
/// Every way the bot reads and names a mode (ruleset). Shared by the bot and the scores observer, so a mode is
/// parsed and named the same everywhere.
/// </summary>
public static class Modes
{
    /// <summary>
    /// Reads a mode however a user or osu! writes it: a word (<c>osu</c>, <c>std</c>, <c>standard</c>, <c>taiko</c>,
    /// <c>catch</c>, <c>ctb</c>, <c>fruits</c>, <c>mania</c>) or a letter (<c>o</c>, <c>t</c>, <c>c</c>, <c>m</c>),
    /// alone or after <c>mode=</c>. Case and surrounding spaces do not matter. Numbers are not modes here: in a command
    /// a number is a nickname or an id; use <see cref="FromId" /> where osu! gives the ruleset id.
    /// </summary>
    public static bool TryParse(string? text, out Playmode mode)
    {
        Playmode? parsed = Parse(text);
        mode = parsed ?? default;
        return parsed is not null;
    }

    /// <inheritdoc cref="TryParse" />
    public static Playmode? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        string normalized = text.Trim().ToLowerInvariant();
        if (normalized.StartsWith("mode="))
            normalized = normalized["mode=".Length..];

        return normalized switch
        {
            "o" or "osu" or "std" or "standard" or "standart" => Playmode.Osu,
            "t" or "taiko" => Playmode.Taiko,
            "c" or "catch" or "ctb" or "fruits" => Playmode.Catch,
            "m" or "mania" => Playmode.Mania,
            _ => null
        };
    }

    /// <summary>The mode with this ruleset id, or null when the id is not one of osu!'s four.</summary>
    public static Playmode? FromId(int? rulesetId) =>
        rulesetId is >= 0 and <= 3 ? (Playmode)rulesetId.Value : null;

    /// <summary>A ruleset id written as text (<c>"2"</c>), as in callback data and links.</summary>
    public static Playmode? FromId(string? rulesetId) =>
        int.TryParse(rulesetId, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture,
            out int id) ? FromId(id) : null;

    /// <summary>The mode osu! gives as a ruleset name (<c>osu</c>, <c>taiko</c>, <c>fruits</c>, <c>mania</c>) or id.</summary>
    public static Playmode? FromOsu(string? rulesetName, int? rulesetId = null) =>
        Parse(rulesetName) ?? FromId(rulesetId);

    /// <summary>The ruleset name osu! API uses: <c>osu</c>, <c>taiko</c>, <c>fruits</c>, <c>mania</c>.</summary>
    public static string ToRuleset(this Playmode mode) => mode switch
    {
        Playmode.Osu => Ruleset.Osu,
        Playmode.Taiko => Ruleset.Taiko,
        Playmode.Catch => Ruleset.Fruits,
        Playmode.Mania => Ruleset.Mania,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode.")
    };

    /// <summary>The name players use: <c>osu!std</c>, <c>osu!taiko</c>, <c>osu!catch</c>, <c>osu!mania</c>.</summary>
    public static string ToGamemode(this Playmode mode) => mode switch
    {
        Playmode.Osu => "osu!std",
        Playmode.Taiko => "osu!taiko",
        Playmode.Catch => "osu!catch",
        Playmode.Mania => "osu!mania",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode.")
    };
}
