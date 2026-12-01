using SosuBot.Helpers.OutputText;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using osu.Game.Rulesets.Scoring;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using static SosuBot.Services.Ai.Tools.AiJson;
using GameMod = osu.Game.Rulesets.Mods.Mod;
using ModClassic = osu.Game.Rulesets.Mods.ModClassic;

namespace SosuBot.Services.Ai.Tools;

// Beatmaps: one difficulty, whole sets, search, leaderboards and pp.

public sealed record GetBeatmapArgs(
    [Description("Beatmap (difficulty) id, the number after /b/ or after # in a link")] int BeatmapId);

[AiTool("get_beatmap", "A beatmap difficulty by id: title, mapper, status, stars, bpm, length, CS/AR/OD/HP, max combo.")]
public sealed class GetBeatmapTool(AiOsu osu) : AiTool<GetBeatmapArgs>
{
    protected override async Task<object> RunAsync(GetBeatmapArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        if (await osu.BeatmapAsync(args.BeatmapId) is not { } beatmap)
            return new { error = "beatmap not found" };

        BeatmapsetExtended? set = beatmap.BeatmapsetId is { } setId
            ? await osu.Cache.GetOrCacheBeatmapset(setId, osu.Api)
            : null;
        return new
        {
            Title = $"{set?.Artist} - {set?.Title} [{beatmap.Version}]",
            Mapper = set?.Creator,
            beatmap.Status,
            Mode = beatmap.Mode,
            Stars = AiToolFormat.Round(beatmap.DifficultyRating, 2),
            Bpm = AiToolFormat.Round(beatmap.BPM, 0),
            LengthSeconds = beatmap.TotalLength,
            Cs = beatmap.CS,
            Ar = beatmap.AR,
            Od = beatmap.Accuracy,
            Hp = beatmap.Drain,
            beatmap.MaxCombo,
            beatmap.Playcount,
            Link = $"{AiOsu.Site}/b/{beatmap.Id}"
        };
    }
}

public enum BeatmapSearchStatus
{
    Ranked,
    Loved,
    Qualified,
    Any
}

public enum BeatmapSearchSort
{
    Popular,
    Favourites,
    Newest,
    Rating
}

public sealed record SearchBeatmapsArgs(
    [Description("Artist, title, mapper or tags; empty for any")] string Query,
    Playmode Mode,
    [Range(0, 20)] double? MinStars,
    [Range(0, 20)] double? MaxStars,
    [Range(1, 36_000)] int? MaxLengthSeconds,
    [Range(1, 1000)] double? MinBpm,
    [Range(1, 1000)] double? MaxBpm,
    BeatmapSearchStatus Status,
    BeatmapSearchSort Sort,
    [Range(1, SearchBeatmapsArgs.MaxResults)] int Limit) : IValidatableArguments
{
    public const int MaxResults = 8;

    public string? Validate() =>
        MinStars > MaxStars ? "min_stars is above max_stars"
        : MinBpm > MaxBpm ? "min_bpm is above max_bpm"
        : null;
}

[AiTool("search_beatmaps",
    "Searches osu! beatmaps, e.g. to recommend maps for a player's level. Filters apply to difficulties.")]
public sealed class SearchBeatmapsTool(AiOsu osu) : AiTool<SearchBeatmapsArgs>
{
    protected override async Task<object> RunAsync(SearchBeatmapsArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        // osu!'s own search syntax: free text plus key<value filters.
        List<string> query = [args.Query.Trim()];
        if (args.MinStars is { } a) query.Add($"stars>={AiToolFormat.F(a)}");
        if (args.MaxStars is { } b) query.Add($"stars<={AiToolFormat.F(b)}");
        if (args.MaxLengthSeconds is { } l) query.Add($"length<={l}");
        if (args.MinBpm is { } c) query.Add($"bpm>={AiToolFormat.F(c)}");
        if (args.MaxBpm is { } d) query.Add($"bpm<={AiToolFormat.F(d)}");

        var mode = (int)args.Mode;
        string sort = args.Sort switch
        {
            BeatmapSearchSort.Favourites => "favourites_desc",
            BeatmapSearchSort.Newest => "ranked_desc",
            BeatmapSearchSort.Rating => "rating_desc",
            _ => "plays_desc"
        };
        string url = $"{BanchoApiV2.ApiMainFunctionsBaseAddress.TrimEnd('/')}/beatmapsets/search" +
                     $"?q={Uri.EscapeDataString(string.Join(' ', query).Trim())}&m={mode}" +
                     $"&s={args.Status.ToString().ToLowerInvariant()}&sort={sort}";

        JsonObject? response = await osu.Api.MakeRequestAsync<JsonObject>(url, HttpMethod.Get,
            cancellationToken: cancellationToken);
        var results = new List<object>();
        foreach (JsonNode? set in response?["beatmapsets"]?.AsArray() ?? [])
        {
            if (set is null) continue;
            var difficulties = (set["beatmaps"]?.AsArray() ?? [])
                .Where(beatmap => beatmap?["mode_int"]?.GetValue<int>() == mode)
                .Select(beatmap => new
                {
                    Id = beatmap!["id"]!.GetValue<int>(),
                    Version = beatmap["version"]?.GetValue<string>(),
                    Stars = Math.Round(beatmap["difficulty_rating"]?.GetValue<double>() ?? 0, 2),
                    LengthSeconds = beatmap["total_length"]?.GetValue<int>(),
                    Bpm = beatmap["bpm"]?.GetValue<double>()
                })
                .Where(beatmap => (args.MinStars is null || beatmap.Stars >= args.MinStars) &&
                                  (args.MaxStars is null || beatmap.Stars <= args.MaxStars))
                .OrderBy(beatmap => beatmap.Stars)
                .Take(3)
                .Select(beatmap => new
                {
                    beatmap.Version, beatmap.Stars, beatmap.LengthSeconds, beatmap.Bpm,
                    Link = $"{AiOsu.Site}/b/{beatmap.Id}"
                })
                .ToArray();
            if (difficulties.Length == 0) continue;

            results.Add(new
            {
                Title = $"{set["artist"]?.GetValue<string>()} - {set["title"]?.GetValue<string>()}",
                Mapper = set["creator"]?.GetValue<string>(),
                Status = set["status"]?.GetValue<string>(),
                Plays = set["play_count"]?.GetValue<int>(),
                Favourites = set["favourite_count"]?.GetValue<int>(),
                Difficulties = difficulties
            });
            if (results.Count == args.Limit) break;
        }

        return results.Count == 0 ? new { error = "nothing found, try wider filters" } : new { Results = results };
    }
}

public sealed record CalculatePpArgs(
    int BeatmapId,
    [Description("null for the beatmap's own mode")] Playmode? Mode,
    [Description("Mod acronyms like HDDT or HR, empty for no mods")] string Mods,
    [Description("Accuracy in percent, e.g. 98.5")] [Range(1.0, 100.0)] double Accuracy,
    [Range(0, 100_000)] int Misses,
    [Description("Max combo of the play; null for a full combo")] [Range(0, 1_000_000)] int? Combo);

[AiTool("calculate_pp",
    "Official osu! pp for a play on a beatmap: pp for the given accuracy and misses plus pp for a full combo, for osu!lazer scoring and for osu!stable (Classic) scoring. Use it to judge scores or answer 'how much pp would X give'.")]
public sealed class CalculatePpTool(AiOsu osu, PlayEvaluator playEvaluator) : AiTool<CalculatePpArgs>
{
    protected override async Task<object> RunAsync(CalculatePpArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        if (await osu.BeatmapAsync(args.BeatmapId) is not { } beatmap)
            return new { error = "beatmap not found" };
        Playmode mode = args.Mode ?? Modes.FromOsu(beatmap.Mode, beatmap.ModeInt) ?? Playmode.Osu;
        string modsText = args.Mods.Replace("+", "").Replace(" ", "").Replace(",", "");
        if (modsText.Equals("NM", StringComparison.OrdinalIgnoreCase)) modsText = "";
        if (!modsText.TryParseMods(mode, out GameMod[] mods))
            return new { error = $"unknown mods {modsText}" };

        double accuracy = args.Accuracy / 100;
        Dictionary<HitResult, int>? missStatistics =
            args.Misses > 0 ? new Dictionary<HitResult, int> { [HitResult.Miss] = args.Misses } : null;
        // Both scoring systems, like /calc, so Sonya quotes the same numbers as the bot's commands.
        PlayEvaluation lazer = await playEvaluator.EvaluateAsync(
            Play.Hypothetical(mode, mods, ScoringSystem.Lazer, accuracy, missStatistics, args.Combo), beatmap,
            cancellationToken);
        PlayEvaluation stable = await playEvaluator.EvaluateAsync(
            Play.Hypothetical(mode, mods, ScoringSystem.Stable, accuracy, missStatistics, args.Combo), beatmap,
            cancellationToken);

        if (lazer.Outcome == PlayEvaluationOutcome.BeatmapTooLong || stable.Outcome == PlayEvaluationOutcome.BeatmapTooLong)
            return new { error = "the beatmap is too long to calculate" };
        if (!lazer.IsEvaluated || !stable.IsEvaluated)
            return new { error = "could not calculate this play" };

        return new
        {
            Mode = mode.ToGamemode(),
            Mods = ModsText.Of(mods),
            Accuracy = Math.Round((lazer.Accuracy ?? accuracy) * 100, 2),
            args.Misses,
            Combo = $"{args.Combo ?? lazer.MaxCombo}/{lazer.MaxCombo}",
            Lazer = new { Pp = AiToolFormat.Round(lazer.Pp, 1), FullComboPp = AiToolFormat.Round(lazer.IfFcPp, 1) },
            Stable = new { Pp = AiToolFormat.Round(stable.Pp, 1), FullComboPp = AiToolFormat.Round(stable.IfFcPp, 1) },
            Stars = AiToolFormat.Round(lazer.StarRating, 2)
        };
    }
}

public sealed record GetBeatmapsetArgs(
    [Description("Set id, the number after /beatmapsets/ or /s/")] int? BeatmapsetId,
    [Description("Any difficulty id of the set, the number after /b/ or after #")] int? BeatmapId)
    : IValidatableArguments
{
    public string? Validate() =>
        BeatmapsetId is null && BeatmapId is null ? "give a beatmapset_id or a beatmap_id" : null;
}

[AiTool("get_beatmapset",
    "A whole beatmapset: artist, title, mapper, status and ranked date, plays, favourites, genre, language, tags, nominators, all difficulties. Give one of the ids.")]
public sealed class GetBeatmapsetTool(AiOsu osu) : AiTool<GetBeatmapsetArgs>
{
    protected override async Task<object> RunAsync(GetBeatmapsetArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        long? setId = args.BeatmapsetId;
        if (setId is null && args.BeatmapId is { } beatmapId)
            setId = (await osu.BeatmapAsync(beatmapId))?.BeatmapsetId;
        if (setId is null)
            return new { error = "beatmap not found" };

        JsonObject? set = await osu.GetAsync<JsonObject>($"/beatmapsets/{setId}", cancellationToken);
        if (set is null)
            return new { error = "beatmapset not found" };

        Dictionary<long, string> people = Items(set["related_users"])
            .Where(user => Long(user, "id") is not null && Str(user, "username") is not null)
            .GroupBy(user => Long(user, "id")!.Value)
            .ToDictionary(group => group.Key, group => Str(group.First(), "username")!);
        string? creator = Str(set, "creator");

        return new
        {
            Title = $"{Str(set, "artist")} - {Str(set, "title")}",
            Mapper = creator,
            Status = Str(set, "status"),
            Submitted = Date(set, "submitted_date"),
            Ranked = Date(set, "ranked_date"),
            Plays = Long(set, "play_count"),
            Favourites = Long(set, "favourite_count"),
            Bpm = Dbl(set, "bpm", 0),
            Genre = Str(set["genre"], "name"),
            Language = Str(set["language"], "name"),
            Source = Str(set, "source") is { Length: > 0 } source ? source : null,
            Tags = Str(set, "tags") is { Length: > 0 } tags ? AiText.Truncate(tags, 300) : null,
            Nominators = Items(set["current_nominations"])
                .Select(nomination => Long(nomination, "user_id") is { } id && people.TryGetValue(id, out string? name)
                    ? name
                    : null)
                .OfType<string>()
                .Distinct()
                .ToArray(),
            Video = Bool(set, "video") == true ? true : (bool?)null,
            Storyboard = Bool(set, "storyboard") == true ? true : (bool?)null,
            Description = Str(set["description"], "description") is { Length: > 0 } description
                ? AiText.Truncate(AiText.HtmlToText(description), 500)
                : null,
            Difficulties = Items(set["beatmaps"])
                .OrderBy(beatmap => Long(beatmap, "mode_int"))
                .ThenBy(beatmap => Dbl(beatmap, "difficulty_rating"))
                .Take(20)
                .Select(beatmap => new
                {
                    Version = Str(beatmap, "version"),
                    Mode = Str(beatmap, "mode"),
                    Stars = Dbl(beatmap, "difficulty_rating"),
                    LengthSeconds = Long(beatmap, "total_length"),
                    MaxCombo = Long(beatmap, "max_combo"),
                    Mapper = GuestMapper(beatmap, creator),
                    Link = $"{AiOsu.Site}/b/{Long(beatmap, "id")}"
                })
                .ToArray(),
            Link = $"{AiOsu.Site}/beatmapsets/{setId}"
        };
    }

    private static string? GuestMapper(JsonNode beatmap, string? creator)
    {
        string[] owners = Items(beatmap["owners"]).Select(owner => Str(owner, "username")).OfType<string>().ToArray();
        return owners.Length > 0 && !owners.Contains(creator, StringComparer.OrdinalIgnoreCase)
            ? string.Join(", ", owners)
            : null;
    }
}

public sealed record GetBeatmapLeaderboardArgs(
    int BeatmapId,
    [Description("A mode for converts; null for the beatmap's own mode")] Playmode? Mode,
    [Range(1, 10)] int Limit);

[AiTool("get_beatmap_leaderboard", "Global top scores on a beatmap difficulty: who is #1, with what mods, accuracy and pp.")]
public sealed class GetBeatmapLeaderboardTool(AiOsu osu) : AiTool<GetBeatmapLeaderboardArgs>
{
    protected override async Task<object> RunAsync(GetBeatmapLeaderboardArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        JsonObject? response = await osu.GetAsync<JsonObject>(
            $"/beatmaps/{args.BeatmapId}/scores?limit={args.Limit}{(args.Mode is { } m ? $"&mode={m.ToRuleset()}" : "")}",
            cancellationToken);
        if (response is null)
            return new { error = "beatmap not found" };

        JsonNode[] scores = Items(response["scores"]).Take(args.Limit).ToArray();
        return new
        {
            Beatmap = await osu.BeatmapTitleAsync(args.BeatmapId),
            Scores = scores.Select((score, index) => new { Place = index + 1, Score = AiToolFormat.DescribeRawScore(score) })
                .ToArray(),
            Note = scores.Length == 0 ? "no scores, the map is probably unranked (graveyard/WIP have no leaderboard)" : null
        };
    }
}
