using System.Globalization;
using System.Text.RegularExpressions;
using SosuBot.Database.Models;

namespace SosuBot.Beatmaps;

/// <summary>
///     A link to a beatmap or a beatmapset on the osu! website, as people paste it: <c>osu.ppy.sh/b/1</c>,
///     <c>osu.ppy.sh/beatmaps/1</c>, <c>osu.ppy.sh/s/2</c>, <c>osu.ppy.sh/beatmapsets/2#taiko/1</c>, old links with
///     <c>?m=1</c>, optionally followed by <c>+HDDT</c> and a <c>-</c> that asks the bot not to answer with the card.
/// </summary>
/// <param name="Text">The link as it was matched, mods and minus included.</param>
/// <param name="BeatmapId">The difficulty, when the link names one.</param>
/// <param name="BeatmapsetId">The set, for set links.</param>
/// <param name="Mode">The mode named after <c>#</c> or by <c>?m=</c>/<c>?mode=</c>.</param>
/// <param name="Mods">The acronyms after <c>+</c>, as written.</param>
/// <param name="SkipsCard">The link ends with <c>-</c>: no beatmap card for it.</param>
public sealed partial record BeatmapLink(
    string Text,
    int? BeatmapId,
    int? BeatmapsetId,
    Playmode? Mode,
    string? Mods,
    bool SkipsCard)
{
    [GeneratedRegex(
        @"(?>https?:\/\/)?(?>osu|old)\.ppy\.sh\/(?<kind>beatmapsets|beatmaps|b|s)\/(?<first>\d+)(?:\/?\#(?<mode>[a-z]+)?(?:\/(?<second>\d+))?)?\/?(?<query>\?[\w=&%.]*)?(?:\s?\+(?<mods>[a-z0-9]+))?(?<minus>-)?",
        RegexOptions.IgnoreCase)]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"[?&](?:m|mode)=(?<mode>\w+)", RegexOptions.IgnoreCase)]
    private static partial Regex ModeParameterRegex();

    /// <summary>The first beatmap link in <paramref name="text" />.</summary>
    public static BeatmapLink? Parse(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        Match match = LinkRegex().Match(text);
        if (!match.Success || !int.TryParse(match.Groups["first"].Value, CultureInfo.InvariantCulture, out int first))
            return null;

        bool isSet = match.Groups["kind"].Value.ToLowerInvariant() is "s" or "beatmapsets";
        int? second = int.TryParse(match.Groups["second"].Value, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : null;
        Match modeParameter = ModeParameterRegex().Match(match.Groups["query"].Value);
        Playmode? mode = ModeOf(match.Groups["mode"].Value) ??
                         (modeParameter.Success ? ModeOf(modeParameter.Groups["mode"].Value) : null);

        return new BeatmapLink(
            match.Value,
            isSet ? second : first,
            isSet ? first : null,
            mode,
            match.Groups["mods"].Success ? match.Groups["mods"].Value : null,
            match.Groups["minus"].Success);
    }

    /// <summary>The first beatmap link among <paramref name="texts" />.</summary>
    public static BeatmapLink? FirstIn(IEnumerable<string>? texts) =>
        texts?.Select(Parse).FirstOrDefault(link => link is not null);

    /// <summary>A link names the mode by osu!'s word (<c>#fruits/…</c>) or by the ruleset id (<c>?m=2</c>).</summary>
    private static Playmode? ModeOf(string name) => Modes.FromId(name) ?? Modes.Parse(name);
}
