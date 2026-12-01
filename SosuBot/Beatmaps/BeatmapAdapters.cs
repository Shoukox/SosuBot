using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using Telegram.Bot.Types;

namespace SosuBot.Beatmaps;

/// <summary>The osu! API v2 behind the bot's cache.</summary>
public sealed class CachedOsuBeatmaps(CachingHelper cachingHelper, BanchoApiV2 osuApi) : IOsuBeatmaps
{
    public Task<BeatmapExtended?> FindBeatmapAsync(int beatmapId, CancellationToken cancellationToken) =>
        cachingHelper.GetOrCacheBeatmap(beatmapId, osuApi, cancellationToken);

    public Task<BeatmapsetExtended?> FindBeatmapsetAsync(int beatmapsetId, CancellationToken cancellationToken) =>
        cachingHelper.GetOrCacheBeatmapset(beatmapsetId, osuApi);
}

/// <summary>Chats' last beatmaps in the bot's database; the command's update saves the change.</summary>
public sealed class DatabaseChatBeatmaps(BotContext database) : IChatBeatmaps
{
    public async Task<int?> LastBeatmapIdAsync(long chatId, CancellationToken cancellationToken) =>
        (await database.TelegramChats.FindAsync([chatId], cancellationToken))?.LastBeatmapId;

    public async Task RememberAsync(long chatId, int beatmapId, CancellationToken cancellationToken)
    {
        TelegramChat? chat = await database.TelegramChats.FindAsync([chatId], cancellationToken);
        if (chat is not null)
            chat.LastBeatmapId = beatmapId;
    }
}

/// <summary>Builds <see cref="BeatmapRequest" />s from Telegram messages and words lookup failures.</summary>
public static class TelegramBeatmapRequests
{
    /// <summary>
    ///     The beatmap request of a command, and its arguments without the link. A link can also hide behind the
    ///     command's text, so the message's own links count too.
    /// </summary>
    public static (BeatmapRequest Request, IReadOnlyList<string> Remaining) ToBeatmapRequest(this Message message,
        IReadOnlyList<string> parameters)
    {
        (BeatmapLink? link, IReadOnlyList<string> rest) = BeatmapLookup.SplitArguments(parameters);
        link ??= BeatmapLink.FirstIn(message.GetAllLinks());
        BeatmapLink? replyLink = message.ReplyToMessage is { } replied
            ? BeatmapLink.FirstIn(replied.GetAllLinks())
            : null;
        return (new BeatmapRequest(message.Chat.Id, link, replyLink), rest);
    }

    /// <param name="usage">What to say when there is no beatmap to go by.</param>
    public static string ErrorText(this BeatmapLookupResult result, ILocalization language, string usage) =>
        result.Outcome == BeatmapLookupOutcome.NotFound ? language.error_beatmapNotFound : usage;
}
