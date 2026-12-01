namespace SosuBot.Shared;

/// <summary>The country the bot's community statistics are about, as osu! writes it.</summary>
public static class CountryCode
{
    public const string Uzbekistan = "uz";
}

/// <summary>
/// The time in Tashkent, where the community lives: a «day» of the daily statistics is a Tashkent day for the bot and
/// the observer alike.
/// </summary>
public static class TashkentTime
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tashkent");

    /// <summary>The Tashkent wall-clock time of a moment. A time that is not marked UTC is taken as the host's local time.</summary>
    public static DateTime Of(DateTime dateTime) =>
        TimeZoneInfo.ConvertTimeFromUtc(dateTime.Kind == DateTimeKind.Utc ? dateTime : dateTime.ToUniversalTime(), Zone);

    /// <inheritdoc cref="Of(DateTime)" />
    public static DateTime Of(DateTimeOffset dateTime) => Of(dateTime.UtcDateTime);

    public static DateTime Now => Of(DateTime.UtcNow);

    /// <summary>The current Tashkent day.</summary>
    public static DateTime Today => Now.Date;
}
