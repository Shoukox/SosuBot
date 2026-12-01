using OsuApi.BanchoV2.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.Helpers.OutputText;

/// <summary>
/// The answer of <c>/userbest</c> in pages of <see cref="PageSize" /> best scores, with buttons that turn the page
/// (<c>OsuUserBestCallback</c>). The buttons carry the page, the mode and the player; each page is fetched again.
/// </summary>
public static class UserBestPages
{
    public const int PageSize = 5;
    public const string CallbackCommand = "userbest";

    public static string Text(ILocalization language, long playerId, string playerName, Playmode mode,
        IReadOnlyList<Score> scores, int page)
    {
        string text = $"{UserHelper.GetUserProfileUrlWrappedInUsernameString((int)playerId, playerName.EncodeHtml()!)} " +
                      $"(<b>{mode.ToGamemode()}</b>)\n\n";
        for (var i = 0; i < scores.Count; i++)
            text += $"{page * PageSize + i + 1}. " + ScoreText.Of(language, scores[i], mode);

        return text;
    }

    /// <summary>The scores of a page with their places among the player's best.</summary>
    public static Func<Score, int, (Score Score, int Number)> Numbered(int page) =>
        (score, index) => (score, page * PageSize + index + 1);

    /// <summary>«◀️ page ▶️». The number of pages is not known up front: turning past the last one does nothing.</summary>
    public static InlineKeyboardMarkup Keyboard(int page, long playerId, Playmode mode, string playerName)
    {
        string Data(int target) => $"{CallbackCommand} {target} {(int)mode} {playerId} {playerName}";
        return new InlineKeyboardMarkup(
            InlineKeyboardButton.WithCallbackData("◀️", Data(Math.Max(page - 1, 0))),
            InlineKeyboardButton.WithCallbackData($"{page + 1}", Data(page)),
            InlineKeyboardButton.WithCallbackData("▶️", Data(page + 1)));
    }

    /// <summary>
    /// The page a button asks for; <c>null</c> when its data is not a page button. Buttons sent before the pages were
    /// shared said «previous»/«next» and the page they were on, and still work.
    /// </summary>
    public static PageRequest? Parse(string? data)
    {
        string[] parts = (data ?? "").Split(' ');
        if (parts.Length < 5 || parts[0] != CallbackCommand)
            return null;

        int page;
        string[] rest;
        if (parts[1] is "next" or "previous")
        {
            if (parts.Length < 6 || !int.TryParse(parts[2], out int shown))
                return null;
            page = parts[1] == "next" ? shown + 1 : shown - 1;
            rest = parts[3..];
        }
        else
        {
            if (!int.TryParse(parts[1], out page))
                return null;
            rest = parts[2..];
        }

        return page >= 0 && Modes.FromId(rest[0]) is { } mode && long.TryParse(rest[1], out long playerId)
            ? new PageRequest(page, mode, playerId, string.Join(' ', rest[2..]))
            : null;
    }

    public sealed record PageRequest(int Page, Playmode Mode, long PlayerId, string PlayerName);
}
