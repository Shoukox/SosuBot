using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;

namespace SosuBot.Services.Ai.Tools;

// What the bot itself knows: its chats, its users and its commands.

public sealed record GetChatRankingArgs(Playmode Mode, [Range(1, 20)] int Count);

[AiTool("get_chat_ranking",
    "Top players of the current group chat by pp, from the bot's own data (like /chatstats). Only works in groups.")]
public sealed class GetChatRankingTool(IServiceScopeFactory scopeFactory) : AiTool<GetChatRankingArgs>
{
    protected override async Task<object> RunAsync(GetChatRankingArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        if (context.PrivateChat)
            return new { error = "this is a private chat, the chat ranking works only in groups" };

        Playmode mode = args.Mode;
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        BotContext database = scope.ServiceProvider.GetRequiredService<BotContext>();

        TelegramChat? chat = await database.TelegramChats.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ChatId == context.ChatId, cancellationToken);
        List<long> memberIds = (chat?.ChatMembers ?? []).Distinct().ToList();
        if (memberIds.Count == 0)
            return new { error = "the bot knows no players of this chat yet" };

        HashSet<long> excluded = (chat!.ExcludeFromChatstats ?? []).ToHashSet();
        List<OsuUser> members = await database.OsuUsers.AsNoTracking()
            .Where(user => memberIds.Contains(user.TelegramId) && user.OsuUsername != "")
            .ToListAsync(cancellationToken);

        // The same rules as /chatstats: one row per osu! account, excluded players left out.
        var players = members
            .Where(user => !excluded.Contains(user.OsuUserId))
            .GroupBy(user => user.OsuUserId > 0 ? $"osu:{user.OsuUserId}" : user.OsuUsername.Trim().ToLowerInvariant())
            .Select(group => group.OrderByDescending(user => user.GetPP(mode)).First())
            .Where(user => user.GetPP(mode) > 0)
            .OrderByDescending(user => user.GetPP(mode))
            .Take(args.Count)
            .Select((user, index) => new
            {
                Place = index + 1,
                Username = user.OsuUsername,
                Pp = Math.Round(user.GetPP(mode), 0),
                Accuracy = SavedStats.AccuracyOf(user, mode) is { } accuracy ? Math.Round(accuracy, 2) : (double?)null
            })
            .ToArray();

        return players.Length == 0
            ? new { error = $"no players of this chat have pp in {mode.ToGamemode()}" }
            : new
            {
                Mode = mode.ToGamemode(),
                Players = players,
                Note = "pp as the bot saved it last time, it can lag behind the profile a little"
            };
    }
}

public sealed record GetBotUserArgs(
    [Description("Telegram @username of a chat member; null for the person writing to you")] string? TelegramUsername);

[AiTool("get_bot_user",
    "What the bot knows about a Telegram user. Without a username: the person writing to you, with their linked osu! account, default mode, last saved stats and the players tracked in this chat. With a @username of someone in this chat: only their linked osu! nickname and mode.")]
public sealed class GetBotUserTool(IServiceScopeFactory scopeFactory, TelegramUserDirectory telegramUsers, AiOsu osu)
    : AiTool<GetBotUserArgs>
{
    protected override async Task<object> RunAsync(GetBotUserArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        BotContext database = scope.ServiceProvider.GetRequiredService<BotContext>();

        string username = (args.TelegramUsername ?? "").Trim().TrimStart('@');
        long memberId = context.SpeakerId;
        if (username.Length > 0 && !telegramUsers.TryGetUserId(username, out memberId))
            return new { error = $"the bot has not seen @{username}" };

        // Someone else: only their linked nickname, and only for a member of this chat.
        if (memberId != context.SpeakerId)
        {
            TelegramChat? chat = await database.TelegramChats.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ChatId == context.ChatId, cancellationToken);
            if (context.PrivateChat || chat?.ChatMembers?.Contains(memberId) != true)
                return new { error = $"@{username} is not a member of this chat" };

            OsuUser? member = await database.OsuUsers.AsNoTracking()
                .FirstOrDefaultAsync(user => user.TelegramId == memberId, cancellationToken);
            return member is null || member.OsuUsername.Length == 0
                ? new { error = $"@{username} has not linked an osu! account (/set nickname)" }
                : new { TelegramUsername = username, OsuUsername = member.OsuUsername, Mode = member.OsuMode.ToGamemode() };
        }

        OsuUser? speaker = await database.OsuUsers.AsNoTracking()
            .FirstOrDefaultAsync(user => user.TelegramId == context.SpeakerId, cancellationToken);
        int[] trackedIds = context.PrivateChat
            ? []
            : await database.TrackedPlayerSubscriptions.AsNoTracking()
                .Where(subscription => subscription.ChatId == context.ChatId)
                .Select(subscription => subscription.PlayerId)
                .ToArrayAsync(cancellationToken);
        string[] tracked = await osu.UsernamesAsync(trackedIds, cancellationToken);

        if (speaker is null || speaker.OsuUsername.Length == 0)
        {
            return new
            {
                Linked = false,
                Hint = "no osu! account linked, it is done with /set nickname",
                TrackedInThisChat = context.PrivateChat ? null : tracked
            };
        }

        return new
        {
            Linked = true,
            OsuUsername = speaker.OsuUsername,
            Link = speaker.OsuUserId > 0 ? $"{AiOsu.Site}/users/{speaker.OsuUserId}" : null,
            DefaultMode = speaker.OsuMode.ToGamemode(),
            SavedStats = Enum.GetValues<Playmode>()
                .Where(mode => speaker.GetPP(mode) > 0)
                .Select(mode => new
                {
                    Mode = mode.ToGamemode(),
                    Pp = Math.Round(speaker.GetPP(mode), 0),
                    Accuracy = SavedStats.AccuracyOf(speaker, mode) is { } accuracy ? Math.Round(accuracy, 2) : (double?)null,
                    PlayTimeHours = SavedStats.PlayTimeOf(speaker, mode) / 3600
                })
                .ToArray(),
            StatsNote = "saved by the bot the last time this player used it; get_osu_user has live numbers",
            TrackedInThisChat = context.PrivateChat ? null : tracked
        };
    }
}

/// <summary>The stats the bot saved for a linked player, by mode.</summary>
internal static class SavedStats
{
    public static double? AccuracyOf(OsuUser user, Playmode mode) => mode switch
    {
        Playmode.Taiko => user.TaikoAccuracyValue,
        Playmode.Catch => user.CatchAccuracyValue,
        Playmode.Mania => user.ManiaAccuracyValue,
        _ => user.StdAccuracyValue
    };

    public static long? PlayTimeOf(OsuUser user, Playmode mode) => mode switch
    {
        Playmode.Taiko => user.TaikoPlayTimeValue,
        Playmode.Catch => user.CatchPlayTimeValue,
        Playmode.Mania => user.ManiaPlayTimeValue,
        _ => user.StdPlayTimeValue
    };
}

public sealed record GetBotHelpArgs(
    [Description("One command like /calc or /render; null for the whole guide")] string? Command);

[AiTool("get_bot_help",
    "The guide to SosuBot's commands: what each does, its parameters, aliases and examples. Use it to explain a command or to point to the right one.")]
public sealed class GetBotHelpTool : AiTool<GetBotHelpArgs>
{
    private const string CommandGuideFile = "ai-bot-commands.txt";

    private static readonly Lazy<string> CommandGuide = new(() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, CommandGuideFile)).Replace("\r\n", "\n").Trim());

    protected override Task<object> RunAsync(GetBotHelpArgs args, AiToolContext context,
        CancellationToken cancellationToken) => Task.FromResult(Help(args.Command));

    private static object Help(string? requested)
    {
        string command = (requested ?? "").Trim().ToLowerInvariant();
        if (command.Length == 0)
            return new { Guide = CommandGuide.Value };

        command = "/" + command.TrimStart('/').Split('@', ' ')[0];
        var word = new Regex($@"(?<![\w/]){Regex.Escape(command)}(?!\w)", RegexOptions.IgnoreCase);
        string[] blocks = CommandGuide.Value.Split("\n\n")
            .Where(block => word.IsMatch(block.Split('\n')[0]))
            .ToArray();

        return blocks.Length > 0
            ? new { Command = command, Help = string.Join("\n\n", blocks) }
            : new { error = $"the bot has no command {command}", Guide = CommandGuide.Value };
    }
}

/// <summary>Reactions a bot may set without Premium; the ones that fit a playful persona.</summary>
public sealed record ReactArgs(
    [AllowedValues("❤", "🥰", "😍", "😘", "😁", "🤣", "😭", "🙈", "🤔", "👀", "🔥", "💯", "🏆", "👏", "😎", "🤗", "😇",
        "🤯", "😱", "🥱", "🫡", "💅", "🤡", "🗿", "🌚", "😐", "😢", "🎉")]
    string Emoji);

[AiTool("react",
    "Puts a reaction on the message you are answering, like a person would. Use it sometimes, not every time.")]
public sealed class ReactTool : AiTool<ReactArgs>
{
    /// <summary>The emoji Sonya may react with: the allowed values of <see cref="ReactArgs.Emoji" />.</summary>
    public static readonly IReadOnlyList<string> Reactions = typeof(ReactArgs).GetConstructors()[0].GetParameters()
        .Single(parameter => parameter.Name == nameof(ReactArgs.Emoji))
        .GetCustomAttribute<AllowedValuesAttribute>()!.Values.OfType<string>().ToArray();

    protected override async Task<object> RunAsync(ReactArgs args, AiToolContext context,
        CancellationToken cancellationToken) =>
        await context.ReactAsync(args.Emoji)
            ? new { ok = true }
            : new { error = "reaction not allowed in this chat" };
}
