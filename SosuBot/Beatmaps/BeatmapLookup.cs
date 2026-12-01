using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;

namespace SosuBot.Beatmaps;

/// <summary>Which beatmap a command is about, with no Telegram types: see <see cref="BeatmapLookup" />.</summary>
/// <param name="ChatId">The chat whose last beatmap is the fallback.</param>
/// <param name="CommandLink">A link in the command itself.</param>
/// <param name="ReplyLink">A link in the message the command replies to.</param>
public sealed record BeatmapRequest(long ChatId, BeatmapLink? CommandLink = null, BeatmapLink? ReplyLink = null);

/// <summary>Where the beatmap came from.</summary>
public enum BeatmapSource
{
    Command,
    Reply,
    ChatLastBeatmap
}

public enum BeatmapLookupOutcome
{
    Found,

    /// <summary>No link in the command or the reply, and the chat has no last beatmap.</summary>
    NoBeatmap,

    /// <summary>osu! knows no such beatmap or set, or the set has no difficulties.</summary>
    NotFound
}

/// <param name="Beatmapset">Known when the link pointed at a set; otherwise ask for it by the beatmap's set id.</param>
public sealed record BeatmapLookupResult(
    BeatmapLookupOutcome Outcome,
    BeatmapExtended? Beatmap = null,
    BeatmapsetExtended? Beatmapset = null,
    BeatmapSource? Source = null,
    BeatmapLink? Link = null)
{
    public bool IsFound => Outcome == BeatmapLookupOutcome.Found;
}

/// <summary>The beatmaps and sets osu! knows.</summary>
public interface IOsuBeatmaps
{
    Task<BeatmapExtended?> FindBeatmapAsync(int beatmapId, CancellationToken cancellationToken);
    Task<BeatmapsetExtended?> FindBeatmapsetAsync(int beatmapsetId, CancellationToken cancellationToken);
}

/// <summary>The last beatmap the bot showed in each chat.</summary>
public interface IChatBeatmaps
{
    Task<int?> LastBeatmapIdAsync(long chatId, CancellationToken cancellationToken);

    /// <summary>Does nothing for a chat the bot has no record of.</summary>
    Task RememberAsync(long chatId, int beatmapId, CancellationToken cancellationToken);
}

/// <summary>
///     Finds the beatmap a command is about: a link in the command, else a link in the replied message, else the
///     chat's last beatmap. A set link without a difficulty means the set's hardest difficulty (by stars) in the
///     link's mode, or of all of them without one. It is also the one place that remembers a chat's last beatmap.
/// </summary>
public sealed class BeatmapLookup(IOsuBeatmaps osuBeatmaps, IChatBeatmaps chatBeatmaps)
{
    public async Task<BeatmapLookupResult> FindAsync(BeatmapRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.CommandLink is { } commandLink)
            return await FromLinkAsync(commandLink, BeatmapSource.Command, cancellationToken);
        if (request.ReplyLink is { } replyLink)
            return await FromLinkAsync(replyLink, BeatmapSource.Reply, cancellationToken);

        if (await chatBeatmaps.LastBeatmapIdAsync(request.ChatId, cancellationToken) is not { } lastBeatmapId)
            return new BeatmapLookupResult(BeatmapLookupOutcome.NoBeatmap);

        BeatmapExtended? beatmap = await osuBeatmaps.FindBeatmapAsync(lastBeatmapId, cancellationToken);
        return beatmap is null
            ? new BeatmapLookupResult(BeatmapLookupOutcome.NotFound, Source: BeatmapSource.ChatLastBeatmap)
            : new BeatmapLookupResult(BeatmapLookupOutcome.Found, beatmap, Source: BeatmapSource.ChatLastBeatmap);
    }

    /// <summary>Makes <paramref name="beatmapId" /> the chat's last beatmap, after a command showed it.</summary>
    public Task RememberAsync(long chatId, int beatmapId, CancellationToken cancellationToken = default) =>
        chatBeatmaps.RememberAsync(chatId, beatmapId, cancellationToken);

    /// <summary>
    ///     The difficulty a set link without one means: the hardest by stars in <paramref name="mode" />, or of all
    ///     difficulties when there is no mode or the set has none in it.
    /// </summary>
    public static int? PickDifficulty(BeatmapsetExtended beatmapset, Playmode? mode)
    {
        List<Beatmap> difficulties = (beatmapset.Beatmaps ?? []).Where(beatmap => beatmap.Id is not null).ToList();
        List<Beatmap> inMode = mode is { } wanted
            ? difficulties.Where(beatmap => beatmap.Mode == wanted.ToRuleset()).ToList()
            : [];
        return (inMode.Count > 0 ? inMode : difficulties).MaxBy(beatmap => beatmap.DifficultyRating ?? 0)?.Id;
    }

    /// <summary>
    ///     Splits a command's arguments into the first beatmap link and the rest, which name the player, the mode
    ///     or the play.
    /// </summary>
    public static (BeatmapLink? Link, IReadOnlyList<string> Remaining) SplitArguments(IReadOnlyList<string> parameters)
    {
        for (var i = 0; i < parameters.Count; i++)
        {
            if (BeatmapLink.Parse(parameters[i]) is { } link)
                return (link, parameters.Where((_, index) => index != i).ToArray());
        }

        return (null, parameters.ToArray());
    }

    private async Task<BeatmapLookupResult> FromLinkAsync(BeatmapLink link, BeatmapSource source,
        CancellationToken cancellationToken)
    {
        BeatmapsetExtended? beatmapset = null;
        int? beatmapId = link.BeatmapId;
        if (beatmapId is null && link.BeatmapsetId is { } beatmapsetId)
        {
            beatmapset = await osuBeatmaps.FindBeatmapsetAsync(beatmapsetId, cancellationToken);
            beatmapId = beatmapset is null ? null : PickDifficulty(beatmapset, link.Mode);
        }

        BeatmapExtended? beatmap = beatmapId is { } id
            ? await osuBeatmaps.FindBeatmapAsync(id, cancellationToken)
            : null;
        return beatmap is null
            ? new BeatmapLookupResult(BeatmapLookupOutcome.NotFound, Source: source, Link: link)
            : new BeatmapLookupResult(BeatmapLookupOutcome.Found, beatmap, beatmapset, source, link);
    }
}
