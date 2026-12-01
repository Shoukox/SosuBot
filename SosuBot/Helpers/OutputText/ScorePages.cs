using SosuBot.Graphics;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Calculators;
using SosuBot.Extensions;
using SosuBot.PerformanceCalculator;
using SosuBot.Localization;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.Helpers.OutputText;

/// <summary>
/// The text answer of /score in pages of <see cref="PageSize" /> scores, with buttons that turn the page
/// (<c>OsuScoreCallback</c>). The buttons carry the beatmap, the player and the mode, so a page is fetched again.
/// </summary>
public static class ScorePages
{
    public const int PageSize = 5;
    public const string CallbackCommand = "score";

    /// <summary>The player's best score for each set of mods, the highest first.</summary>
    public static Score[] BestPerMods(IEnumerable<Score> scores) => scores
        // The same mods at another speed are another set, and stable and lazer scores are not comparable.
        .GroupBy(score => (ModsText.Of(score.Mods), ModsText.ScoredOnStable(score.Mods)))
        .Select(group => group.MaxBy(score => score.TotalScore)!)
        .OrderByDescending(score => score.TotalScore)
        .ToArray();

    public static int PageCount(int scores) => Math.Max(1, (scores + PageSize - 1) / PageSize);

    /// <summary>The page within range: turning past the last page comes back to the first, and the other way.</summary>
    public static int Wrap(int page, int scores)
    {
        int count = PageCount(scores);
        return (page % count + count) % count;
    }

    public static string Text(ILocalization language, int playerId, string playerName,
        IReadOnlyList<Score> scores, BeatmapExtended beatmap, BeatmapsetExtended beatmapset, Playmode playmode, int page)
    {
        string text = $"{UserHelper.GetUserProfileUrlWrappedInUsernameString(playerId, $"<b>{playerName.EncodeHtml()}</b>")}\n\n";
        foreach (Score score in scores.Skip(Wrap(page, scores.Count) * PageSize).Take(PageSize))
            text += ScoreText.Of(language, score, playmode, beatmap, beatmapset);

        return text;
    }

    /// <summary>«◀️ page/pages ▶️», or <c>null</c> when everything fits one page.</summary>
    public static InlineKeyboardMarkup? Keyboard(int page, int scores, int beatmapId, int playerId, Playmode playmode,
        string playerName)
    {
        int count = PageCount(scores);
        if (count <= 1)
            return null;

        page = Wrap(page, scores);
        string Data(int target) => $"{CallbackCommand} {target} {beatmapId} {playerId} {(int)playmode} {playerName}";
        return new InlineKeyboardMarkup(
            InlineKeyboardButton.WithCallbackData("◀️", Data(Wrap(page - 1, scores))),
            InlineKeyboardButton.WithCallbackData($"{page + 1}/{count}", Data(page)),
            InlineKeyboardButton.WithCallbackData("▶️", Data(Wrap(page + 1, scores))));
    }

    /// <summary>What a page button says; <c>null</c> when its data is not one.</summary>
    public static PageRequest? Parse(string? data)
    {
        string[] parts = (data ?? "").Split(' ', 6);
        return parts.Length == 6 && parts[0] == CallbackCommand && int.TryParse(parts[1], out int page) &&
               int.TryParse(parts[2], out int beatmapId) && int.TryParse(parts[3], out int playerId) &&
               Modes.FromId(parts[4]) is { } mode
            ? new PageRequest(page, beatmapId, playerId, mode, parts[5])
            : null;
    }

    public sealed record PageRequest(int Page, int BeatmapId, int PlayerId, Playmode Playmode, string PlayerName);
}
