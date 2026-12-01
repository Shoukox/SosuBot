using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using static SosuBot.Services.Ai.Tools.AiJson;

namespace SosuBot.Services.Ai.Tools;

// osu! players: profiles, scores and what they did recently.

public sealed record GetOsuUserArgs(
    [Description("osu! username or numeric user id")] string User,
    [Description("null for the player's main mode")] Playmode? Mode);

[AiTool("get_osu_user", "osu! profile of a player: pp, ranks, accuracy, play count and time, grade counts.")]
public sealed class GetOsuUserTool(AiOsu osu) : AiTool<GetOsuUserArgs>
{
    protected override async Task<object> RunAsync(GetOsuUserArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        if (await osu.FindUserAsync(args.User, args.Mode, cancellationToken) is not { } user)
            return new { error = "player not found" };

        UserStatistics? s = user.Statistics;
        return new
        {
            user.Username,
            user.Id,
            Country = user.CountryCode,
            Mode = (args.Mode ?? AiToolFormat.ModeOf(user)).ToGamemode(),
            Pp = AiToolFormat.Round(s?.Pp, 0),
            GlobalRank = s?.GlobalRank,
            CountryRank = s?.CountryRank,
            Accuracy = AiToolFormat.Round(s?.HitAccuracy, 2),
            PlayCount = s?.PlayCount,
            PlayTimeHours = s?.PlayTime / 3600,
            Level = s?.Level?.Current,
            MaxCombo = s?.MaximumCombo,
            Grades = s?.GradeCounts is { } g ? new { SSH = g.SSH, SS = g.SS, SH = g.SH, S = g.S, A = g.A } : null,
            HighestRank = user.RankHighest?.Rank,
            Joined = user.JoinDate?.Value?[..Math.Min(10, user.JoinDate.Value.Length)],
            user.Playstyle,
            user.IsSupporter,
            PreviousUsernames = user.PreviousUsernames is { Length: > 0 } names ? names : null,
            Link = $"{AiOsu.Site}/users/{user.Id}"
        };
    }
}

public enum UserScoreType
{
    Best,
    Recent,
    Firsts,
    Pinned
}

public sealed record GetUserScoresArgs(
    [Description("osu! username or numeric user id")] string User,
    UserScoreType Type,
    [Description("null for the player's main mode")] Playmode? Mode,
    [Range(1, 10)] int Limit);

[AiTool("get_user_scores",
    "A player's scores: best (top plays), recent (plays of the last 24 hours, fails included), firsts (#1 ranks) or pinned.")]
public sealed class GetUserScoresTool(AiOsu osu) : AiTool<GetUserScoresArgs>
{
    protected override async Task<object> RunAsync(GetUserScoresArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        if (await osu.FindUserAsync(args.User, args.Mode, cancellationToken) is not { } user)
            return new { error = "player not found" };

        Playmode mode = args.Mode ?? AiToolFormat.ModeOf(user);
        string type = args.Type.ToString().ToLowerInvariant();
        GetUserScoresResponse? response = await osu.Api.Users.GetUserScores(user.Id!.Value, type,
            new GetUserScoreQueryParameters
            {
                Mode = mode.ToRuleset(),
                Limit = args.Limit,
                IncludeFails = args.Type == UserScoreType.Recent ? 1 : null
            });

        return new
        {
            Player = user.Username,
            Mode = mode.ToGamemode(),
            Type = type,
            Scores = (response?.Scores ?? []).Select(AiToolFormat.DescribeScore).ToArray()
        };
    }
}

public sealed record GetUserBeatmapScoreArgs(
    [Description("osu! username or numeric user id")] string User,
    int BeatmapId,
    [Description("null for the beatmap's own mode")] Playmode? Mode);

[AiTool("get_user_beatmap_score", "A player's best score on one beatmap and its place on the global leaderboard.")]
public sealed class GetUserBeatmapScoreTool(AiOsu osu) : AiTool<GetUserBeatmapScoreArgs>
{
    protected override async Task<object> RunAsync(GetUserBeatmapScoreArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        if (await osu.FindUserAsync(args.User, args.Mode, cancellationToken) is not { Id: { } userId } user)
            return new { error = "player not found" };

        JsonObject? response = await osu.GetAsync<JsonObject>(
            $"/beatmaps/{args.BeatmapId}/scores/users/{userId}{(args.Mode is { } m ? $"?mode={m.ToRuleset()}" : "")}",
            cancellationToken);
        string? title = await osu.BeatmapTitleAsync(args.BeatmapId);
        if (response?["score"] is not { } score)
            return new { error = $"{user.Username} has no score on this beatmap", Beatmap = title };

        return new
        {
            Player = user.Username,
            Beatmap = title,
            LeaderboardPlace = Long(response, "position"),
            Score = AiToolFormat.DescribeRawScore(score)
        };
    }
}

public sealed record GetUserActivityArgs(
    [Description("osu! username or numeric user id")] string User,
    [Range(1, 15)] int Limit);

[AiTool("get_user_activity",
    "A player's recent events: new #1-#1000 ranks on maps, lost #1s, medals, ranked or uploaded beatmaps, name changes, supporter.")]
public sealed class GetUserActivityTool(AiOsu osu) : AiTool<GetUserActivityArgs>
{
    protected override async Task<object> RunAsync(GetUserActivityArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        if (await osu.FindUserAsync(args.User, null, cancellationToken) is not { Id: { } userId } user)
            return new { error = "player not found" };

        JsonArray? events = await osu.GetAsync<JsonArray>($"/users/{userId}/recent_activity?limit={args.Limit}",
            cancellationToken);
        var described = Items(events).Take(args.Limit)
            .Select(item => new { Date = Date(item, "created_at"), Event = DescribeEvent(item) })
            .Where(item => item.Event is not null)
            .ToArray();
        return new
        {
            Player = user.Username,
            Events = described,
            Note = described.Length == 0 ? "no recent activity (the API keeps only the last 30 days)" : null
        };
    }

    /// <summary>One line about a recent-activity event; <c>null</c> for kinds not worth telling.</summary>
    private static string? DescribeEvent(JsonNode item)
    {
        string? beatmap = Str(item["beatmap"], "title");
        string? beatmapLink = Str(item["beatmap"], "url") is { } url ? AiOsu.Site + url : null;
        string? beatmapset = Str(item["beatmapset"], "title");
        string onMap = $"{beatmap} {beatmapLink}".Trim();
        return Str(item, "type") switch
        {
            "rank" => $"got #{Long(item, "rank")} ({Str(item, "scoreRank")}) in {Str(item, "mode")} on {onMap}",
            "rankLost" => $"lost #1 in {Str(item, "mode")} on {onMap}",
            "achievement" => $"unlocked the medal «{Str(item["achievement"], "name")}»",
            "beatmapsetApprove" => $"beatmapset {beatmapset} became {Str(item, "approval")}",
            "beatmapsetUpload" => $"uploaded the beatmapset {beatmapset}",
            "beatmapsetUpdate" => $"updated the beatmapset {beatmapset}",
            "beatmapsetRevive" => $"revived the beatmapset {beatmapset}",
            "beatmapsetDelete" => $"deleted the beatmapset {beatmapset}",
            "beatmapPlaycount" => $"played {beatmap} {Long(item, "count")} times",
            "usernameChange" => $"changed name from {Str(item["user"], "previousUsername")}",
            "userSupportFirst" => "became an osu!supporter",
            "userSupportAgain" => "bought osu!supporter again",
            "userSupportGift" => "got osu!supporter as a gift",
            _ => null
        };
    }
}
