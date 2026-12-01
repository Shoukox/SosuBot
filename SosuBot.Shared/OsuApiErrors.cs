using System.Net;

namespace SosuBot.Shared;

/// <summary>How the bot and the observer read the errors of the osu! API.</summary>
public static class OsuApiErrors
{
    /// <summary>
    /// osu! answered 422: it understood the request and refuses it (mods it cannot rate, a score feed cursor that is too
    /// old). OsuApi does not always fill <see cref="HttpRequestException.StatusCode" />, but the message carries it.
    /// </summary>
    public static bool IsUnprocessable(HttpRequestException exception) =>
        exception.StatusCode == HttpStatusCode.UnprocessableEntity ||
        exception.Message.Contains("422", StringComparison.Ordinal);
}
