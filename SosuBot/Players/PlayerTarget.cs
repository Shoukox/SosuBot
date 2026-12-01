using System.Globalization;
using SosuBot.Helpers.OutputText;

namespace SosuBot.Players;

/// <summary>The player that the arguments of a command point at.</summary>
public abstract record PlayerTarget
{
    private PlayerTarget()
    {
    }

    /// <summary>An osu! username.</summary>
    public sealed record OsuName(string Name) : PlayerTarget;

    /// <summary>An osu! user id: a profile link, or a number where the command asks for an id.</summary>
    public sealed record OsuId(long Id) : PlayerTarget;

    /// <summary>A Telegram <c>@username</c>: the player is that user's linked player.</summary>
    public sealed record TelegramUsername(string Username) : PlayerTarget;

    /// <summary>A Telegram user mentioned without a username (or a known user): their linked player.</summary>
    public sealed record TelegramUser(long Id, string DisplayName) : PlayerTarget;

    /// <summary>
    ///     Reads the player part of the arguments. Plain text is an osu! username, a profile link is an id, and
    ///     <c>@name</c> is a Telegram user (osu! usernames never contain <c>@</c>).
    /// </summary>
    /// <param name="text">The arguments with everything else (mode, count, links to beatmaps) removed.</param>
    /// <param name="numberIsId">Whether a bare number is an osu! user id, as in <c>/userid</c>.</param>
    public static PlayerTarget? Parse(string? text, bool numberIsId = false)
    {
        string trimmed = text?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            return null;

        if (trimmed.StartsWith('@'))
        {
            string username = trimmed.TrimStart('@').Trim();
            return username.Length == 0 ? null : new TelegramUsername(username);
        }

        if (OsuHelper.ParseOsuUserLink([trimmed], out int? linkedId) is not null)
        {
            if (linkedId is { } id)
                return new OsuId(id);

            // osu.ppy.sh/users/<name> also opens a profile.
            string[] segments = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries);
            int users = Array.FindIndex(segments, segment => segment is "users" or "u");
            string name = users >= 0 && users + 1 < segments.Length
                ? Uri.UnescapeDataString(segments[users + 1])
                : string.Empty;
            return name.Length == 0 ? null : new OsuName(name);
        }

        if (numberIsId && long.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out long number) &&
            number > 0)
            return new OsuId(number);

        return new OsuName(trimmed);
    }
}
