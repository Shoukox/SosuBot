using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Graphics;
using SosuBot.Localization;
using SosuBot.PerformanceCalculator;

namespace SosuBot.Helpers.OutputText;

/// <summary>
/// The text of one score, the same in every command that lists scores (<c>/score</c>, <c>/lastbest</c>,
/// <c>/userbest</c> and its buttons, a score link): grade (F for a failed play), beatmap, hits, accuracy, mods,
/// combo out of the beatmap's maximum, pp, when it was set and a link to it. <c>/last</c> shows more and keeps its own
/// layout, but takes the same values from here.
/// </summary>
public static class ScoreText
{
    /// <param name="mode">The mode of the score, which for a converted beatmap is not the beatmap's own.</param>
    /// <param name="beatmap">The beatmap with its full details; without it the score's own copy is used.</param>
    /// <param name="beatmapset">The beatmapset for the title; without it the score's own copy is used.</param>
    public static string Of(ILocalization language, Score score, Playmode mode, BeatmapExtended? beatmap = null,
        BeatmapsetExtended? beatmapset = null)
    {
        int? beatmapId = beatmap?.Id ?? score.BeatmapId;
        string status = beatmap?.Status?.ToString() ?? score.Beatmap?.Status?.ToString() ??
                        score.Beatmapset?.Status?.ToString() ?? "";

        return LocalizationMessageHelper.CommandScore(language,
            Grade(score),
            beatmap?.Url ?? $"{OsuConstants.BaseBeatmapUrl}{beatmapId}",
            (beatmapset?.Title ?? score.Beatmapset?.Title).EncodeHtml() ?? "",
            (beatmap?.Version ?? score.Beatmap?.Version).EncodeHtml() ?? "",
            status,
            HitsText(score, mode),
            $"{score.Statistics?.Miss ?? 0}",
            ScoreFormat.AccuracyOfFraction(score.Accuracy),
            $"+{ModsText.Of(score.Mods)}",
            $"{score.MaxCombo}",
            $"{score.BeatmapMaxCombo() ?? beatmap?.MaxCombo ?? score.Beatmap?.MaxCombo}",
            ScoreFormat.Pp(score.Pp),
            $"({score.EndedAt:dd.MM.yyyy HH:mm}) {Link(score.Id, "link")}");
    }

    /// <summary>The grade with its emoji: «🟡SS», «🟣F».</summary>
    public static string Grade(Score score)
    {
        string rank = ScoreFormat.RankOf(score.Rank, score.Passed);
        return RankEmoji(rank) + ScoreFormat.Grade(rank);
    }

    /// <summary>«2032/98/1» as the mode counts its hits.</summary>
    public static string HitsText(Score score, Playmode mode) =>
        Hits.Text((score.Statistics ?? new ScoreStatistics()).ToStatistics(), mode);

    /// <summary>The emoji of a rank (XH, X, SH, S, A … F): white for silver, yellow for gold.</summary>
    public static string RankEmoji(string? rank) => rank?.Trim().ToUpperInvariant() switch
    {
        "XH" or "SH" => "⚪️",
        "X" or "S" => "🟡",
        "A" => "🟢",
        "B" => "🔵",
        "C" => "🟠",
        "D" => "🔴",
        "F" => "🟣",
        _ => ""
    };

    /// <summary>A link to the score on the website.</summary>
    public static string Link(long? scoreId, string text) =>
        scoreId is { } id ? $"<a href=\"{OsuConstants.BaseScoreUrl}{id}\">{text}</a>" : text;
}
