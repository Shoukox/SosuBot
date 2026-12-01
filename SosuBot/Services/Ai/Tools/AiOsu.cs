using SosuBot.Helpers.OutputText;
using SosuBot.Graphics;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.PerformanceCalculator;
using SosuBot.Players;

namespace SosuBot.Services.Ai.Tools;

/// <summary>What several tools read from osu!: raw API endpoints, players and beatmap titles.</summary>
public sealed class AiOsu(BanchoApiV2 osuApi, CachingHelper cachingHelper, IServiceScopeFactory scopeFactory)
{
    public const string Site = "https://osu.ppy.sh";

    public BanchoApiV2 Api => osuApi;

    public CachingHelper Cache => cachingHelper;

    /// <summary>GET on osu! API v2; <paramref name="pathAndQuery" /> starts with "/". <c>null</c> on 404.</summary>
    public async Task<T?> GetAsync<T>(string pathAndQuery, CancellationToken cancellationToken) where T : JsonNode =>
        await osuApi.MakeRequestAsync<T>(BanchoApiV2.ApiMainFunctionsBaseAddress.TrimEnd('/') + pathAndQuery,
            HttpMethod.Get, cancellationToken: cancellationToken);

    /// <summary>A player by osu! username or numeric id, as the model writes them.</summary>
    public async Task<UserExtend?> FindUserAsync(string user, Playmode? mode, CancellationToken cancellationToken)
    {
        // The model writes osu! names as "@name" too, and a bare number here is an osu! id.
        if (PlayerTarget.Parse(user.Trim().TrimStart('@'), numberIsId: true) is not { } target)
            return null;

        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        PlayerLookupResult result = await scope.ServiceProvider.GetRequiredService<PlayerLookup>()
            .FindAsync(new PlayerRequest(target, mode, SenderId: 0), cancellationToken);
        return result.Player;
    }

    public Task<BeatmapExtended?> BeatmapAsync(int beatmapId) => cachingHelper.GetOrCacheBeatmap(beatmapId, osuApi);

    public async Task<string?> BeatmapTitleAsync(int beatmapId)
    {
        if (await BeatmapAsync(beatmapId) is not { } beatmap)
            return null;

        BeatmapsetExtended? set = beatmap.BeatmapsetId is { } setId
            ? await cachingHelper.GetOrCacheBeatmapset(setId, osuApi)
            : null;
        return $"{set?.Artist} - {set?.Title} [{beatmap.Version}] {Site}/b/{beatmapId}";
    }

    /// <summary>osu! usernames for player ids in one request; ids it cannot resolve are left out.</summary>
    public async Task<string[]> UsernamesAsync(int[] ids, CancellationToken cancellationToken)
    {
        if (ids.Length == 0)
            return [];

        string query = string.Join('&', ids.Take(50).Select(id => $"ids[]={id}"));
        JsonObject? response = await GetAsync<JsonObject>($"/users?{query}", cancellationToken);
        return AiJson.Items(response?["users"]).Select(user => AiJson.Str(user, "username")).OfType<string>().ToArray();
    }
}

/// <summary>Readers for raw osu! API JSON that tolerate missing and differently typed fields.</summary>
public static class AiJson
{
    public static string? Str(JsonNode? node, string key) =>
        node?[key] is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    public static long? Long(JsonNode? node, string key) =>
        node?[key] is JsonValue value
            ? value.TryGetValue(out long number) ? number
            : value.TryGetValue(out double real) ? (long)real : null
            : null;

    public static double? Dbl(JsonNode? node, string key, int digits = 2) =>
        node?[key] is JsonValue value && value.TryGetValue(out double number) ? Math.Round(number, digits) : null;

    public static bool? Bool(JsonNode? node, string key) =>
        node?[key] is JsonValue value && value.TryGetValue(out bool flag) ? flag : null;

    /// <summary>The date part of an ISO timestamp from the API.</summary>
    public static string? Date(JsonNode? node, string key) =>
        Str(node, key) is { Length: >= 10 } text ? text[..10] : null;

    public static IEnumerable<JsonNode> Items(JsonNode? node) =>
        node is JsonArray array ? array.OfType<JsonNode>() : [];
}

/// <summary>How tool results look: compact snake_case JSON with only what a reply needs.</summary>
public static class AiToolFormat
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public static double? Round(float? value, int digits) => value is { } v ? Math.Round(v, digits) : null;

    public static double? Round(double? value, int digits) => value is { } v ? Math.Round(v, digits) : null;

    /// <summary>A number for osu!'s search syntax.</summary>
    public static string F(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public static Playmode ModeOf(UserExtend user) => Modes.Parse(user.Playmode) ?? Playmode.Osu;

    /// <summary>A score from the typed API models.</summary>
    public static object DescribeScore(Score score) => new
    {
        Beatmap = $"{score.Beatmapset?.Artist} - {score.Beatmapset?.Title} [{score.Beatmap?.Version}]",
        BeatmapId = score.BeatmapId,
        Stars = Round(score.Beatmap?.DifficultyRating, 2),
        Status = score.Beatmap?.Status,
        Mods = ModsText.Of(score.Mods),
        Accuracy = Round(score.Accuracy * 100, 2),
        Combo = $"{score.MaxCombo}/{score.Beatmap?.MaxCombo}",
        Rank = ScoreFormat.RankOf(score.Rank, score.Passed),
        Pp = Round(score.Pp, 1),
        Misses = score.Statistics?.Miss,
        Hits = score.Statistics is { } st ? Calculators.Hits.Text(st.ToStatistics(), Modes.FromId(score.RulesetId) ?? Playmode.Osu) : null,
        Date = score.EndedAt?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        Link = score.Id is { } id ? $"{AiOsu.Site}/scores/{id}" : null
    };

    /// <summary>A leaderboard score as the API returns it, in the lazer or the legacy shape.</summary>
    public static object DescribeRawScore(JsonNode score)
    {
        JsonNode? statistics = score["statistics"];
        string mods = string.Concat(AiJson.Items(score["mods"])
            .Select(mod => mod is JsonValue value && value.TryGetValue(out string? acronym) ? acronym : AiJson.Str(mod, "acronym"))
            .Where(acronym => acronym is not null and not "CL"));
        return new
        {
            Player = AiJson.Str(score["user"], "username"),
            Country = AiJson.Str(score["user"], "country_code"),
            Mods = mods.Length == 0 ? "NM" : mods,
            Accuracy = AiJson.Dbl(score, "accuracy", 4) is { } accuracy ? Math.Round(accuracy * 100, 2) : (double?)null,
            Combo = AiJson.Long(score, "max_combo"),
            FullCombo = AiJson.Bool(score, "is_perfect_combo") ?? AiJson.Bool(score, "legacy_perfect") ?? AiJson.Bool(score, "perfect"),
            Misses = AiJson.Long(statistics, "miss") ?? AiJson.Long(statistics, "count_miss") ?? 0,
            Rank = AiJson.Str(score, "rank"),
            Pp = AiJson.Dbl(score, "pp", 1),
            Date = AiJson.Date(score, "ended_at") ?? AiJson.Date(score, "created_at"),
            Link = AiJson.Long(score, "id") is { } id ? $"{AiOsu.Site}/scores/{id}" : null
        };
    }
}
