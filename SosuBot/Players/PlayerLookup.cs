using System.Diagnostics.CodeAnalysis;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Services;

namespace SosuBot.Players;

/// <summary>Everything a player lookup needs to know about one command, without Telegram types.</summary>
/// <param name="Target">The player in the arguments, or <c>null</c> when the arguments name nobody.</param>
/// <param name="Mode">The mode given explicitly in the arguments.</param>
/// <param name="SenderId">The Telegram user who sent the command.</param>
/// <param name="ReplyAuthorId">
///     The author of the message the command replies to, when the reply should pick the player. Commands where the
///     reply means something else (the beatmap in <c>/score</c>) leave it <c>null</c>.
/// </param>
public sealed record PlayerRequest(PlayerTarget? Target, Playmode? Mode, long SenderId, long? ReplyAuthorId = null);

public enum PlayerLookupOutcome
{
    Found,

    /// <summary>The arguments name nobody and there is no linked player to fall back to.</summary>
    NeedName,

    /// <summary>osu! has no such player.</summary>
    NotFound,

    /// <summary>The mentioned Telegram user is unknown to the bot or has no linked player.</summary>
    MentionNotLinked
}

/// <param name="Player">The player as osu! returns them, with statistics for <paramref name="Mode" />.</param>
/// <param name="Mode">The mode the reply should show.</param>
/// <param name="LinkedTelegramId">Whose linked player this is, when the player was found through a link.</param>
/// <param name="Query">What was looked for: shown in <see cref="PlayerLookupOutcome.NotFound" /> and
/// <see cref="PlayerLookupOutcome.MentionNotLinked" /> messages.</param>
public sealed record PlayerLookupResult(
    PlayerLookupOutcome Outcome,
    UserExtend? Player,
    Playmode Mode,
    long? LinkedTelegramId,
    string? Query)
{
    [MemberNotNullWhen(true, nameof(Player))]
    public bool IsFound => Outcome == PlayerLookupOutcome.Found;

    internal static readonly PlayerLookupResult NeedName = new(PlayerLookupOutcome.NeedName, null, default, null, null);

    internal static PlayerLookupResult NotFound(string query) =>
        new(PlayerLookupOutcome.NotFound, null, default, null, query);

    internal static PlayerLookupResult MentionNotLinked(string mention) =>
        new(PlayerLookupOutcome.MentionNotLinked, null, default, null, mention);
}

/// <summary>Players as osu! knows them.</summary>
public interface IOsuPlayerDirectory
{
    /// <param name="mode">Statistics of this mode, or of the player's own mode when <c>null</c>.</param>
    Task<UserExtend?> FindByNameAsync(string name, Playmode? mode, CancellationToken cancellationToken);

    /// <param name="mode">Statistics of this mode, or of the player's own mode when <c>null</c>.</param>
    Task<UserExtend?> FindByIdAsync(long id, Playmode? mode, CancellationToken cancellationToken);
}

/// <summary>A user's linked player: the osu! account set with <c>/set</c> and the mode saved with <c>/mode</c>.</summary>
/// <param name="OsuUserId">The osu! id, or <c>null</c> for old links that only kept the username.</param>
public sealed record LinkedPlayer(long TelegramId, long? OsuUserId, string OsuUsername, Playmode Mode);

/// <summary>Who linked which player.</summary>
public interface ILinkedPlayers
{
    Task<LinkedPlayer?> FindAsync(long telegramId, CancellationToken cancellationToken);
}

/// <summary>
///     Finds the player and the mode a command is about. The player: the one named in the arguments; else the
///     mentioned user's linked player; else, in a reply, the linked player of the replied message's author; else the
///     sender's linked player. The mode: the one given explicitly; else, when no name was given, the linked player's
///     saved mode; else the player's own mode.
/// </summary>
public sealed class PlayerLookup(
    IOsuPlayerDirectory osuPlayers,
    ILinkedPlayers linkedPlayers,
    TelegramUserDirectory telegramUsers)
{
    public async Task<PlayerLookupResult> FindAsync(PlayerRequest request, CancellationToken cancellationToken = default)
    {
        switch (request.Target)
        {
            case PlayerTarget.OsuName name:
                return Found(await osuPlayers.FindByNameAsync(name.Name, request.Mode, cancellationToken),
                    request.Mode, name.Name, linkedTelegramId: null);

            case PlayerTarget.OsuId id:
                return Found(await osuPlayers.FindByIdAsync(id.Id, request.Mode, cancellationToken),
                    request.Mode, id.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    linkedTelegramId: null);

            case PlayerTarget.TelegramUsername mention:
                string shownMention = $"@{mention.Username}";
                if (!telegramUsers.TryGetUserId(mention.Username, out long mentionedId) ||
                    await linkedPlayers.FindAsync(mentionedId, cancellationToken) is not { } mentionedPlayer)
                    return PlayerLookupResult.MentionNotLinked(shownMention);

                return await FoundLinkedAsync(mentionedPlayer, request.Mode, cancellationToken);

            case PlayerTarget.TelegramUser user:
                if (await linkedPlayers.FindAsync(user.Id, cancellationToken) is not { } userPlayer)
                    return PlayerLookupResult.MentionNotLinked(user.DisplayName);

                return await FoundLinkedAsync(userPlayer, request.Mode, cancellationToken);
        }

        if (request.ReplyAuthorId is { } authorId && authorId != request.SenderId &&
            await linkedPlayers.FindAsync(authorId, cancellationToken) is { } authorPlayer)
            return await FoundLinkedAsync(authorPlayer, request.Mode, cancellationToken);

        if (await linkedPlayers.FindAsync(request.SenderId, cancellationToken) is { } ownPlayer)
            return await FoundLinkedAsync(ownPlayer, request.Mode, cancellationToken);

        return PlayerLookupResult.NeedName;
    }

    private async Task<PlayerLookupResult> FoundLinkedAsync(
        LinkedPlayer linked,
        Playmode? requestedMode,
        CancellationToken cancellationToken)
    {
        Playmode mode = requestedMode ?? linked.Mode;
        // The id survives renames; the username can later belong to someone else.
        UserExtend? player = linked.OsuUserId is { } osuUserId
            ? await osuPlayers.FindByIdAsync(osuUserId, mode, cancellationToken)
            : await osuPlayers.FindByNameAsync(linked.OsuUsername, mode, cancellationToken);
        return Found(player, mode, linked.OsuUsername, linked.TelegramId);
    }

    private static PlayerLookupResult Found(UserExtend? player, Playmode? mode, string query, long? linkedTelegramId)
    {
        if (player is null)
            return PlayerLookupResult.NotFound(query);

        Playmode shownMode = mode ?? Modes.Parse(player.Playmode) ?? Playmode.Osu;
        return new PlayerLookupResult(PlayerLookupOutcome.Found, player, shownMode, linkedTelegramId, query);
    }
}
