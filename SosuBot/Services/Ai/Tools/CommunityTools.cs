using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using static SosuBot.Services.Ai.Tools.AiJson;

namespace SosuBot.Services.Ai.Tools;

// Rankings and the osu! community: wiki, news, changelog, spotlights.

public enum RankingType
{
    Performance,
    Score,
    Country
}

public sealed record GetRankingArgs(
    RankingType Type,
    Playmode Mode,
    [Description("Two-letter country code like UZ for one country; null for the whole world. Ignored for type country")]
    string? CountryCode,
    [Range(1, 50)] int Count);

[AiTool("get_ranking",
    "osu! rankings, global or of one country: players by pp (performance) or by ranked score (score), or countries by total pp (country). Use it for 'who is #1', 'best players of Uzbekistan', 'strongest country'.")]
public sealed partial class GetRankingTool(AiOsu osu) : AiTool<GetRankingArgs>
{
    protected override async Task<object> RunAsync(GetRankingArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        string type = args.Type.ToString().ToLowerInvariant();
        string country = (args.CountryCode ?? "").Trim().ToUpperInvariant();
        bool byCountry = args.Type != RankingType.Country && CountryCode().IsMatch(country);

        JsonObject? response = await osu.GetAsync<JsonObject>(
            $"/rankings/{args.Mode.ToRuleset()}/{type}{(byCountry ? $"?country={country}" : "")}", cancellationToken);
        JsonNode[] entries = Items(response?["ranking"]).Take(args.Count).ToArray();
        if (entries.Length == 0)
            return new { error = byCountry ? $"no ranking for country {country}" : "the ranking is empty" };

        if (args.Type == RankingType.Country)
        {
            return new
            {
                Type = "countries by total pp",
                Mode = args.Mode.ToGamemode(),
                Countries = entries.Select((entry, index) => new
                {
                    Place = index + 1,
                    Country = Str(entry["country"], "name") ?? Str(entry, "code"),
                    Code = Str(entry, "code"),
                    ActivePlayers = Long(entry, "active_users"),
                    Pp = Long(entry, "performance"),
                    RankedScore = Long(entry, "ranked_score"),
                    PlayCount = Long(entry, "play_count")
                }).ToArray()
            };
        }

        return new
        {
            Type = args.Type == RankingType.Score ? "players by ranked score" : "players by pp",
            Scope = byCountry ? country : "world",
            Mode = args.Mode.ToGamemode(),
            Players = entries.Select((entry, index) => new
            {
                Place = index + 1,
                Username = Str(entry["user"], "username"),
                Country = byCountry ? null : Str(entry["user"], "country_code"),
                GlobalRank = Long(entry, "global_rank"),
                Pp = Dbl(entry, "pp", 0),
                RankedScore = args.Type == RankingType.Score ? Long(entry, "ranked_score") : null,
                Accuracy = Dbl(entry, "hit_accuracy"),
                PlayCount = Long(entry, "play_count"),
                Link = Long(entry["user"], "id") is { } id ? $"{AiOsu.Site}/users/{id}" : null
            }).ToArray()
        };
    }

    [GeneratedRegex("^[A-Z]{2}$")]
    private static partial Regex CountryCode();
}

public sealed record SearchWikiArgs(
    [Description("Search words, best in English, e.g. 'hit window', 'Hidden mod', 'osu! World Cup'")] string Query,
    [Description("Language of the conversation: ru, en, de, ...; uz and unknown languages use en")] string Locale)
    : IValidatableArguments
{
    public string? Validate() => string.IsNullOrWhiteSpace(Query) ? "query is empty" : null;
}

[AiTool("search_wiki",
    "Searches the official osu! wiki: game mechanics, mods, skills and terms (finger control, aim, streams, jumps, reading), history, tournaments, famous players and maps, rules. Returns page paths for get_wiki_page.")]
public sealed class SearchWikiTool(AiOsu osu) : AiTool<SearchWikiArgs>
{
    private const int MaxResults = 5;

    protected override async Task<object> RunAsync(SearchWikiArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        JsonObject? response = await osu.GetAsync<JsonObject>(
            $"/search?mode=wiki_page&query={Uri.EscapeDataString(args.Query.Trim())}&locale={Wiki.Locale(args.Locale)}",
            cancellationToken);
        var pages = Items(response?["wiki_page"]?["data"])
            .Take(MaxResults)
            .Select(page => new
            {
                Title = Str(page, "title"),
                Subtitle = Str(page, "subtitle"),
                Path = Str(page, "path"),
                Locale = Str(page, "locale"),
                Snippet = Str(page, "markdown") is { } markdown ? Snippet(markdown) : null
            })
            .Where(page => page.Path is not null)
            .ToArray();

        return pages.Length == 0
            ? new { error = "nothing found in the wiki, try other or English words" }
            : new { Pages = pages };
    }

    private static string Snippet(string markdown)
    {
        string text = AiText.CleanWikiMarkdown(markdown);
        string body = string.Join(' ', text.Split('\n').Where(line => line.Length > 0 && !line.StartsWith('#')));
        return AiText.Truncate(body, 200);
    }
}

public sealed record GetWikiPageArgs(
    [Description("Wiki path from search_wiki or a wiki link, e.g. Gameplay/Game_modifier/Hidden")] string Path,
    [Description("ru, en, de, ...")] string Locale,
    [Description("A heading from the outline; null for the outline and the beginning")] string? Section)
    : IValidatableArguments
{
    public string? Validate() => Wiki.PagePath(Path).Length == 0 ? "path is empty" : null;
}

[AiTool("get_wiki_page",
    "Reads an osu! wiki page as plain text. Without a section you get the outline and the beginning; ask for a section to read just that part. Falls back to English when there is no translation.")]
public sealed class GetWikiPageTool(AiOsu osu) : AiTool<GetWikiPageArgs>
{
    protected override async Task<object> RunAsync(GetWikiPageArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        string path = Wiki.PagePath(args.Path);
        string locale = Wiki.Locale(args.Locale);
        JsonObject? page = await osu.GetAsync<JsonObject>($"/wiki/{locale}/{Wiki.EscapePath(path)}", cancellationToken);
        if (page?["markdown"] is null && locale != "en")
        {
            locale = "en";
            page = await osu.GetAsync<JsonObject>($"/wiki/en/{Wiki.EscapePath(path)}", cancellationToken);
        }

        if (Str(page, "markdown") is not { } markdown)
            return new { error = "no such wiki page, find the path with search_wiki" };

        string text = AiText.CleanWikiMarkdown(markdown);
        IReadOnlyList<AiText.Section> sections = AiText.SplitSections(text);
        string[] outline = sections
            .Where(section => section.Level is 2 or 3)
            .Select(section => (section.Level == 3 ? "  " : "") + section.Title)
            .ToArray();
        string link = $"{AiOsu.Site}/wiki/{Str(page, "locale") ?? locale}/{Str(page, "path") ?? path}";

        if (args.Section?.Trim() is { Length: > 0 } sectionName)
        {
            return AiText.FindSection(sections, sectionName) is { } sectionText
                ? new { Title = Str(page, "title"), Section = sectionName, Content = AiText.Truncate(sectionText), Link = link }
                : new { error = "no such section", Outline = outline };
        }

        bool whole = text.Length <= AiText.MaxLongText;
        return new
        {
            Title = Str(page, "title"),
            Subtitle = Str(page, "subtitle"),
            Locale = Str(page, "locale") ?? locale,
            Outline = whole ? null : outline,
            Content = whole ? text : AiText.Truncate(text, AiText.MaxLongText / 2),
            Note = whole ? null : "the page is long: ask for a section from the outline to read more",
            Link = link
        };
    }
}

/// <summary>Wiki paths and locales as the osu! API wants them.</summary>
public static partial class Wiki
{
    /// <summary>A wiki locale the API knows; Uzbek and anything unknown read the English wiki.</summary>
    public static string Locale(string locale)
    {
        locale = locale.Trim().ToLowerInvariant().Replace('_', '-');
        return locale.Length > 0 && locale != "uz" && LocalePattern().IsMatch(locale) ? locale : "en";
    }

    /// <summary>The page path from a bare path or any wiki link, with spaces as underscores.</summary>
    public static string PagePath(string path)
    {
        path = path.Trim().Replace(' ', '_');
        int wiki = path.IndexOf("/wiki/", StringComparison.OrdinalIgnoreCase);
        if (wiki >= 0)
            path = path[(wiki + "/wiki/".Length)..];
        path = path.Split('#', '?')[0].Trim('/');
        return LeadingLocale().Replace(path, "");
    }

    public static string EscapePath(string path) =>
        string.Join('/', path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));

    [GeneratedRegex("^[a-z]{2}(-[a-z]{2})?$")]
    private static partial Regex LocalePattern();

    [GeneratedRegex("^[a-z]{2}(-[a-z]{2})?/")]
    private static partial Regex LeadingLocale();
}

public sealed record GetNewsArgs([Range(1, 8)] int Limit);

[AiTool("get_news", "Latest posts of the official osu! news: tournaments, updates, events, featured artists, project news.")]
public sealed class GetNewsTool(AiOsu osu) : AiTool<GetNewsArgs>
{
    protected override async Task<object> RunAsync(GetNewsArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        JsonObject? response = await osu.GetAsync<JsonObject>($"/news?limit={args.Limit}", cancellationToken);
        var posts = Items(response?["news_posts"])
            .Take(args.Limit)
            .Select(post => new
            {
                Title = Str(post, "title"),
                Date = Date(post, "published_at"),
                Author = Str(post, "author"),
                Preview = Str(post, "preview") is { } preview ? AiText.Truncate(AiText.HtmlToText(preview), 300) : null,
                Slug = Str(post, "slug"),
                Link = Str(post, "slug") is { } slug ? $"{AiOsu.Site}/home/news/{slug}" : null
            })
            .ToArray();
        return posts.Length == 0 ? new { error = "no news" } : new { Posts = posts };
    }
}

public sealed record GetNewsPostArgs(
    [Description("Post slug, e.g. 2026-11-01-osu-world-cup-2026-results")] string Slug) : IValidatableArguments
{
    /// <summary>The slug itself, also from a pasted link.</summary>
    [JsonIgnore]
    public string BareSlug
    {
        get
        {
            string slug = Slug.Trim().TrimEnd('/');
            return slug[(slug.LastIndexOf('/') + 1)..];
        }
    }

    public string? Validate() => GetNewsPostTool.IsSlug(BareSlug) ? null : "slug is not a news slug";
}

[AiTool("get_news_post", "The text of one osu! news post, by the slug from get_news.")]
public sealed partial class GetNewsPostTool(AiOsu osu) : AiTool<GetNewsPostArgs>
{
    public static bool IsSlug(string slug) => NewsSlug().IsMatch(slug);

    protected override async Task<object> RunAsync(GetNewsPostArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        string slug = args.BareSlug;
        JsonObject? post = await osu.GetAsync<JsonObject>($"/news/{slug}", cancellationToken);
        if (post is null)
            return new { error = "no such news post" };

        return new
        {
            Title = Str(post, "title"),
            Date = Date(post, "published_at"),
            Author = Str(post, "author"),
            Content = Str(post, "content") is { } content ? AiText.Truncate(AiText.HtmlToText(content)) : null,
            Link = $"{AiOsu.Site}/home/news/{slug}"
        };
    }

    [GeneratedRegex("^[A-Za-z0-9_.-]{3,200}$")]
    private static partial Regex NewsSlug();
}

public enum ChangelogStream
{
    Lazer,
    Stable,
    Cuttingedge,
    Web
}

public sealed record GetChangelogArgs(ChangelogStream Stream, [Description("Number of releases")] [Range(1, 5)] int Limit);

[AiTool("get_changelog",
    "Recent osu! releases and what changed in them: lazer (the current client), stable (osu! classic), cuttingedge (stable testing) or web (the website).")]
public sealed class GetChangelogTool(AiOsu osu) : AiTool<GetChangelogArgs>
{
    protected override async Task<object> RunAsync(GetChangelogArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        string stream = args.Stream switch
        {
            ChangelogStream.Stable => "stable40",
            ChangelogStream.Cuttingedge => "cuttingedge",
            ChangelogStream.Web => "web",
            _ => "lazer"
        };
        JsonObject? response = await osu.GetAsync<JsonObject>($"/changelog?stream={stream}", cancellationToken);
        var builds = Items(response?["builds"])
            .Take(args.Limit)
            .Select(build => new
            {
                Version = Str(build, "display_version"),
                Date = Date(build, "created_at"),
                Changes = Items(build["changelog_entries"])
                    .Take(15)
                    .Select(entry => new
                    {
                        Title = Str(entry, "title"),
                        Category = Str(entry, "category"),
                        Type = Str(entry, "type"),
                        Major = Bool(entry, "major") == true ? true : (bool?)null
                    })
                    .ToArray(),
                Link = Str(build, "display_version") is { } version
                    ? $"{AiOsu.Site}/home/changelog/{stream}/{Uri.EscapeDataString(version)}"
                    : null
            })
            .ToArray();
        return builds.Length == 0 ? new { error = "no releases found" } : new { Stream = stream, Releases = builds };
    }
}

public sealed record GetSpotlightsArgs(
    Playmode Mode,
    [Description("Id from the list; null for the list")] int? SpotlightId);

[AiTool("get_spotlights",
    "osu! spotlights (seasonal and themed ranking events with their own map pools). Without an id: the latest spotlights; with an id: the top players of that spotlight by ranked score on its maps.")]
public sealed class GetSpotlightsTool(AiOsu osu) : AiTool<GetSpotlightsArgs>
{
    protected override async Task<object> RunAsync(GetSpotlightsArgs args, AiToolContext context,
        CancellationToken cancellationToken)
    {
        if (args.SpotlightId is not { } spotlightId)
        {
            JsonObject? list = await osu.GetAsync<JsonObject>("/spotlights", cancellationToken);
            var spotlights = Items(list?["spotlights"])
                .OrderByDescending(spotlight => Str(spotlight, "start_date"))
                .Take(10)
                .Select(spotlight => new
                {
                    Id = Long(spotlight, "id"),
                    Name = Str(spotlight, "name"),
                    Type = Str(spotlight, "type"),
                    From = Date(spotlight, "start_date"),
                    To = Date(spotlight, "end_date"),
                    Participants = Long(spotlight, "participant_count")
                })
                .ToArray();
            return spotlights.Length == 0 ? new { error = "no spotlights" } : new { Spotlights = spotlights };
        }

        JsonObject? chart = await osu.GetAsync<JsonObject>(
            $"/rankings/{args.Mode.ToRuleset()}/charts?spotlight={spotlightId}", cancellationToken);
        if (chart is null)
            return new { error = "no such spotlight" };

        JsonNode[] beatmapsets = Items(chart["beatmapsets"]).ToArray();
        return new
        {
            Name = Str(chart["spotlight"], "name"),
            From = Date(chart["spotlight"], "start_date"),
            To = Date(chart["spotlight"], "end_date"),
            Mode = args.Mode.ToGamemode(),
            MapCount = beatmapsets.Length,
            Maps = beatmapsets.Take(10).Select(set => $"{Str(set, "artist")} - {Str(set, "title")}").ToArray(),
            Players = Items(chart["ranking"]).Take(20).Select((entry, index) => new
            {
                Place = index + 1,
                Username = Str(entry["user"], "username"),
                Country = Str(entry["user"], "country_code"),
                RankedScore = Long(entry, "ranked_score"),
                Accuracy = Dbl(entry, "hit_accuracy"),
                PlayCount = Long(entry, "play_count")
            }).ToArray()
        };
    }
}
