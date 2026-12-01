namespace SosuBot.Helpers;

public static class OsuConstants
{
    public const string HomePageUrl = "https://osu.ppy.sh/";
    public const string BaseBeatmapUrl = HomePageUrl + "beatmaps/";
    public const string BaseUserProfileUrl = HomePageUrl + "u/";
    public const string BaseUsersUrl = HomePageUrl + "users/";
    public const string BaseScoreUrl = HomePageUrl + "scores/";
    /// <summary>
    /// An image of a beatmapset: <c>card@2x</c> (small, for thumbnails), <c>cover@2x</c> (wide banner),
    /// <c>fullsize</c> (the background at 1920 wide) or <c>raw</c> (the background as uploaded).
    /// </summary>
    public static string BeatmapCover(int beatmapsetId, string kind = "card@2x") =>
        $"https://assets.ppy.sh/beatmaps/{beatmapsetId}/covers/{kind}.jpg";
    public const int TotalAchievementsCount = 352;
}