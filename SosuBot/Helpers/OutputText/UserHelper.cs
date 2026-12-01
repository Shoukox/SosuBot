using Microsoft.EntityFrameworkCore;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Players;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.Helpers.OutputText;

public readonly record struct UserProfileDifferenceTexts(
    string Pp,
    string Accuracy,
    string PlayTime);

public static class UserHelper
{
    /// <summary>
    /// The change of the player's pp, accuracy and play time since the bot last showed this player in this mode, and
    /// the current numbers remembered as the reference for next time. Every way of showing a profile (text, picture or
    /// widget; command, button or link) goes through here, so the reference moves the same way everywhere. The player
    /// is matched by osu! id: the nickname may have changed.
    /// </summary>
    public static async Task<UserProfileDifferenceTexts> CompareWithLastViewAsync(BotContext database, UserExtend user,
        Playmode playmode)
    {
        if (user.Statistics is null || user.Id is not { } osuUserId)
            return new UserProfileDifferenceTexts(string.Empty, string.Empty, string.Empty);

        List<OsuUser> linked = await database.OsuUsers.Where(u => u.OsuUserId == osuUserId).ToListAsync();
        if (linked.Count == 0)
            return new UserProfileDifferenceTexts(string.Empty, string.Empty, string.Empty);

        OsuUser saved = linked[0];
        double? currentAccuracy = user.Statistics.HitAccuracy is { } accuracy ? Convert.ToDouble(accuracy) : null;
        long? currentPlayTime = user.Statistics.PlayTime is { } playTime ? Convert.ToInt64(playTime) : null;
        var differences = new UserProfileDifferenceTexts(
            FormatPpDifference(user.Statistics.Pp, saved.GetPP(playmode)),
            FormatAccuracyDifference(currentAccuracy, saved.GetAccuracy(playmode)),
            FormatPlayTimeDifference(currentPlayTime, saved.GetPlayTime(playmode)));

        foreach (OsuUser osuUser in linked)
            osuUser.Update(user, playmode);

        return differences;
    }

    private static string FormatPpDifference(double? currentValue, double savedValue)
    {
        if (!currentValue.HasValue)
            return string.Empty;

        var difference = currentValue.Value - savedValue;
        return difference.ToString("(+0.00);(-#.##)");
    }

    private static string FormatAccuracyDifference(double? currentValue, double? savedValue)
    {
        if (!currentValue.HasValue || !savedValue.HasValue)
            return string.Empty;

        var difference = currentValue.Value - savedValue.Value;
        return $"({difference.ToString("+0.00;-0.00")})";
    }

    private static string FormatPlayTimeDifference(long? currentValue, long? savedValue)
    {
        if (!currentValue.HasValue || !savedValue.HasValue)
            return string.Empty;

        var difference = currentValue.Value - savedValue.Value;
        if (difference == 0)
            return "(+0m)";

        var sign = difference > 0 ? "+" : "-";
        var duration = TimeSpan.FromSeconds(Math.Abs(difference));

        if (duration.TotalHours >= 1)
        {
            var hours = (long)duration.TotalHours;
            return duration.Minutes == 0
                ? $"({sign}{hours}h)"
                : $"({sign}{hours}h {duration.Minutes}m)";
        }

        if (duration.TotalMinutes >= 1)
            return $"({sign}{duration.Minutes}m)";

        return $"({sign}{duration.Seconds}s)";
    }

    public static string CountryCodeToFlag(string countryCode)
    {
        // Ensure uppercase
        countryCode = countryCode.ToUpperInvariant();

        // Regional indicator offset in Unicode
        const int regionalIndicatorOffset = 0x1F1E6 - 'A';

        var flag = string.Concat(
            countryCode.Select(c => char.ConvertFromUtf32(c + regionalIndicatorOffset))
        );

        return flag;
    }

    public static string GetUserRankText(int? rank)
    {
        var ppText = rank?.ToString() ?? "—";
        return ppText;
    }

    public static string GetUserProfileUrl(int userId)
    {
        return $"{OsuConstants.BaseUserProfileUrl}{userId}";
    }

    public static string GetUserProfileUrlWrappedInUsernameString(int userId, string username)
    {
        return $"<a href=\"{GetUserProfileUrl(userId)}\">{username}</a>";
    }

    /// <summary>The mode buttons under /user. They carry the osu! id, which survives renames.</summary>
    public static InlineKeyboardMarkup BuildUserModeKeyboard(long osuUserId)
    {
        string player = UserButtonPlayer(osuUserId);
        return new InlineKeyboardMarkup(new InlineKeyboardButton[][]
        {
            [
                new InlineKeyboardButton("Standard") { CallbackData = $"user 0 {player}" },
                new InlineKeyboardButton("Taiko") { CallbackData = $"user 1 {player}" }
            ],
            [
                new InlineKeyboardButton("Catch") { CallbackData = $"user 2 {player}" },
                new InlineKeyboardButton("Mania") { CallbackData = $"user 3 {player}" }
            ]
        });
    }

    /// <summary>
    ///     The mode buttons under a /userp picture. The shown mode is marked and its button does nothing, so a click
    ///     on it does not draw the same picture again.
    /// </summary>
    public static InlineKeyboardMarkup BuildUserPictureKeyboard(long osuUserId, Playmode shownMode)
    {
        string player = UserButtonPlayer(osuUserId);
        InlineKeyboardButton Button(string title, Playmode mode) => mode == shownMode
            ? new InlineKeyboardButton($"• {title}") { CallbackData = $"{UserPictureCallbackCommand} {UserPictureShownMode}" }
            : new InlineKeyboardButton(title) { CallbackData = $"{UserPictureCallbackCommand} {(int)mode} {player}" };

        return new InlineKeyboardMarkup(new InlineKeyboardButton[][]
        {
            [Button("Standard", Playmode.Osu), Button("Taiko", Playmode.Taiko)],
            [Button("Catch", Playmode.Catch), Button("Mania", Playmode.Mania)]
        });
    }

    public const string UserPictureCallbackCommand = "userp";
    public const string UserPictureShownMode = "shown";

    /// <summary>The player part of a profile button: <c>#id</c>. Older buttons carry the username instead.</summary>
    public static string UserButtonPlayer(long osuUserId) => $"#{osuUserId}";

    /// <summary>Reads the player part of a profile button, old (username) or new (<c>#id</c>).</summary>
    public static PlayerTarget? ParseUserButtonPlayer(IEnumerable<string> parts)
    {
        string player = string.Join(' ', parts).Trim();
        if (player.StartsWith('#') && long.TryParse(player[1..], out long id) && id > 0)
            return new PlayerTarget.OsuId(id);

        return player.Length == 0 ? null : new PlayerTarget.OsuName(player);
    }
}
