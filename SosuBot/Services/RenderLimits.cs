using SosuBot.Database.Database.Models;

namespace SosuBot.Services;

/// <summary>
/// What a render may cost. A heavy render (a resolution above 720p) counts twice in the hourly limit and may be half
/// as long, but the bot waits longer for it.
/// </summary>
public static class RenderLimits
{
    public const int DefaultWidth = 1280;
    public const int DefaultHeight = 720;
    public const int HighWidth = 1920;
    public const int HighHeight = 1080;

    public static bool IsHeavy(RenderSettings settings) => settings.VideoHeight > DefaultHeight;

    /// <summary>How many of the hourly renders this one takes.</summary>
    public static int Cost(RenderSettings settings) => IsHeavy(settings) ? 2 : 1;

    /// <summary>The longest replay or beatmap that may be rendered.</summary>
    public static TimeSpan MaximumLength(bool heavy, bool experimentalRenderer)
    {
        TimeSpan maximum = TimeSpan.FromMinutes(experimentalRenderer ? 20 : 30);
        return heavy ? maximum / 2 : maximum;
    }

    /// <summary>How long the bot waits for a render. A renderer stops its process after 2000 seconds itself.</summary>
    public static TimeSpan Timeout(RenderSettings settings) => TimeSpan.FromSeconds(IsHeavy(settings) ? 2000 : 1200);
}
