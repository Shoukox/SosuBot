using System.Globalization;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Graphics;
using SosuBot.Localization;

namespace SosuBot.Helpers.OutputText;

/// <summary>
/// The text of a player's profile, the same for <c>/user</c>, its mode buttons and a profile link. The picture
/// (<c>/userp</c>) and the widget show the same numbers drawn.
/// </summary>
public static class UserProfileText
{
    /// <param name="differences">From <see cref="UserHelper.CompareWithLastViewAsync" />.</param>
    public static string Of(ILocalization language, UserExtend user, Playmode playmode,
        UserProfileDifferenceTexts differences)
    {
        UserStatistics statistics = user.Statistics!;
        int achievements = user.UserAchievements?.Length ?? 0;

        return language.command_user.Fill([
            playmode.ToGamemode(),
            UserHelper.GetUserProfileUrlWrappedInUsernameString(user.Id!.Value, user.Username.EncodeHtml() ?? ""),
            UserHelper.GetUserRankText(statistics.GlobalRank),
            UserHelper.GetUserRankText(statistics.CountryRank),
            UserHelper.CountryCodeToFlag(user.CountryCode ?? "nn"),
            ScoreFormat.Pp(statistics.Pp),
            differences.Pp,
            $"{Accuracy(statistics.HitAccuracy)}%",
            differences.Accuracy,
            ScoreFormat.Number(statistics.PlayCount ?? 0, "N0"),
            $"{statistics.PlayTime / 3600}",
            differences.PlayTime,
            RegisteredAt(user)?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "—",
            $"{achievements}",
            $"{OsuConstants.TotalAchievementsCount} ({ScoreFormat.Number((double)achievements / OsuConstants.TotalAchievementsCount * 100, "0.00")}%)",
            $"{statistics.GradeCounts!.SSH}",
            $"{statistics.GradeCounts.SH}",
            $"{statistics.GradeCounts.SS}",
            $"{statistics.GradeCounts.S}",
            $"{statistics.GradeCounts.A}"
        ]);
    }

    /// <summary>A player's accuracy, as the profile on the website shows it: rounded to two decimals.</summary>
    public static string Accuracy(double? percent) =>
        percent is { } value && double.IsFinite(value) ? ScoreFormat.Number(value, "0.00") : "—";

    /// <summary>When the player joined osu!, in UTC; <c>null</c> when the API did not say.</summary>
    public static DateTime? RegisteredAt(UserExtend user) =>
        DateTime.TryParse(user.JoinDate?.Value, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime registeredAt)
            ? registeredAt
            : null;
}
