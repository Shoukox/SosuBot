using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using OpenAI.Responses;
using SosuBot.Database.Models;
using SosuBot.Services.Ai;
using SosuBot.Services.Ai.Tools;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;
using Xunit;

#pragma warning disable OPENAI001

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>The AI's tools without network: their wiring, the text cleanup and the command guide.</summary>
public sealed class AiToolsTests
{
    // Registered but deliberately not documented: admin commands stay secret, /userw and /lw are hidden
    // (Telegram forbade sendWidget for ordinary bots), /ll and /postvideo are not in /help, /ai is in development.
    private static readonly HashSet<string> UndocumentedCommands =
        ["/c", "/db", "/del", "/msg", "/userw", "/lw", "/ll", "/postvideo", "/ai"];

    private static readonly AiToolContext GroupContext = new(-100, PrivateChat: false, SpeakerId: 1, _ => Task.FromResult(true));

    private static readonly AiToolInfo[] Tools = AiTools.Types.Select(AiToolInfo.Of).ToArray();

    [Fact]
    public void EveryToolIsRegisteredOnceUnderItsOwnName()
    {
        Type[] declared = typeof(AiToolbox).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(IAiTool).IsAssignableFrom(type))
            .ToArray();

        Assert.Equal(declared.Select(type => type.Name).Order(), AiTools.Types.Select(type => type.Name).Order());
        Assert.Equal(Tools.Length, Tools.Select(tool => tool.Name).Distinct().Count());
        Assert.All(Tools, tool => Assert.Matches("^[a-z_]+$", tool.Name));
    }

    [Fact]
    public void ToolSchemasSatisfyOpenAiStrictMode()
    {
        foreach (AiToolInfo tool in Tools)
        {
            using JsonDocument schema = JsonDocument.Parse(tool.Schema);
            JsonElement root = schema.RootElement;
            JsonProperty[] properties = root.GetProperty("properties").EnumerateObject().ToArray();
            string[] required = root.GetProperty("required").EnumerateArray().Select(p => p.GetString()!).ToArray();

            Assert.False(root.GetProperty("additionalProperties").GetBoolean(), tool.Name);
            // Strict mode demands every property in "required"; optional ones are nullable instead.
            Assert.Equal(properties.Select(p => p.Name).Order(), required.Order());

            Dictionary<string, JsonPropertyInfo> arguments = AiToolArguments.Options.GetTypeInfo(tool.ArgumentsType)
                .Properties.ToDictionary(p => p.Name);
            foreach (JsonProperty property in properties)
            {
                string where = $"{tool.Name}.{property.Name}";
                JsonPropertyInfo argument = arguments[property.Name];
                Assert.True(property.Value.TryGetProperty("type", out JsonElement type), where);

                bool schemaNullable = type.ValueKind == JsonValueKind.Array &&
                                      type.EnumerateArray().Any(t => t.GetString() == "null");
                bool argumentNullable = argument.AssociatedParameter?.IsNullable ?? argument.IsSetNullable;
                Assert.True(schemaNullable == argumentNullable, $"{where}: optional must be nullable and only then");

                bool hasRange = (argument.AssociatedParameter?.AttributeProvider?.GetCustomAttributes(true) ?? [])
                    .OfType<RangeAttribute>().Any();
                Assert.True(hasRange == property.Value.TryGetProperty("minimum", out _), $"{where}: minimum");
                Assert.True(hasRange == property.Value.TryGetProperty("maximum", out _), $"{where}: maximum");
            }
        }
    }

    [Fact]
    public void ModesAndChoicesAreWords()
    {
        AiToolInfo scores = Tools.Single(tool => tool.Name == "get_user_scores");

        object? parsed = AiToolArguments.Parse(scores.ArgumentsType,
            BinaryData.FromString("""{"user":"mrekk","type":"recent","mode":"catch","limit":3}"""), out string? problem);

        Assert.Null(problem);
        Assert.Equal(new GetUserScoresArgs("mrekk", UserScoreType.Recent, Playmode.Catch, 3), parsed);
        Assert.Contains("""["osu","taiko","catch","mania",null]""", scores.Schema);
    }

    [Theory]
    [InlineData("get_user_scores", """{"user":"mrekk","type":"best","mode":null,"limit":11}""", "limit must be from 1 to 10")]
    [InlineData("get_user_scores", """{"user":"mrekk","type":"best","mode":2,"limit":5}""", "$.mode")]
    [InlineData("get_user_scores", """{"user":"mrekk","type":"top","mode":null,"limit":5}""", "$.type")]
    [InlineData("get_user_scores", """{"user":"mrekk","type":"best","limit":5}""", "mode")]
    [InlineData("get_user_scores", """{"user":"mrekk","type":"best","mode":null,"limit":5,"extra":1}""", "extra")]
    [InlineData("get_beatmapset", """{"beatmapset_id":null,"beatmap_id":null}""", "give a beatmapset_id or a beatmap_id")]
    [InlineData("search_beatmaps", """{"query":"","mode":"osu","min_stars":6,"max_stars":5,"max_length_seconds":null,"min_bpm":null,"max_bpm":null,"status":"ranked","sort":"popular","limit":3}""", "min_stars is above max_stars")]
    [InlineData("react", """{"emoji":"x"}""", "emoji must be one of")]
    [InlineData("get_news_post", """{"slug":"a b"}""", "not a news slug")]
    public void WrongArgumentsSayWhatIsWrong(string toolName, string json, string expected)
    {
        AiToolInfo tool = Tools.Single(t => t.Name == toolName);

        object? parsed = AiToolArguments.Parse(tool.ArgumentsType, BinaryData.FromString(json), out string? problem);

        Assert.Null(parsed);
        Assert.Contains(expected, problem);
    }

    [Fact]
    public async Task TheToolboxTellsWrongArgumentsFromAFailedRequest()
    {
        var toolbox = new AiToolbox([new EchoTool()], NullLogger<AiToolbox>.Instance);

        Assert.Equal("""{"echo":"hihi"}""", await Run("""{"text":"hi","times":2}"""));
        Assert.StartsWith("""{"error":"invalid arguments: times must be from 1 to 3""", await Run("""{"text":"hi","times":9}"""));
        Assert.Equal("""{"error":"the osu! request failed"}""", await Run("""{"text":"fail","times":1}"""));
        Assert.Equal("""{"error":"unknown tool nope"}""",
            await toolbox.ExecuteAsync("nope", BinaryData.FromString("{}"), GroupContext, CancellationToken.None));
        Assert.Contains(OpenAiModel.ToFunctionTools(toolbox.Definitions).Cast<FunctionTool>(), tool => tool.FunctionName == "echo" && tool.StrictModeEnabled == true);

        Task<string> Run(string json) =>
            toolbox.ExecuteAsync("echo", BinaryData.FromString(json), GroupContext, CancellationToken.None);
    }

    [Fact]
    public void ThePromptNamesOnlyToolsThatExist()
    {
        string prompt = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "developer-prompt.txt"));
        HashSet<string> names = Tools.Select(tool => tool.Name).ToHashSet();

        string[] mentioned = Regex.Matches(prompt, @"\b(?:get|search|calculate)_[a-z_]+\b")
            .Select(match => match.Value)
            .Distinct()
            .ToArray();

        Assert.NotEmpty(mentioned);
        Assert.All(mentioned, name => Assert.Contains(name, names));
        // Every tool is explained to Sonya somewhere in her instructions.
        Assert.All(names, name => Assert.Matches($@"\b{name}\b", prompt));
    }

    [Fact]
    public void WikiMarkdownBecomesPlainText()
    {
        const string markdown = """
            ---
            tags:
              - HD
            ---

            # Hidden

            ![Icon](/wiki/shared/mods/HD.png "Hidden")

            **Hidden** (`HD`) hides [approach circles](/wiki/Gameplay/Hit_object/Approach_circle) when AR < 5 [^note].

            ## Score multiplier {id=multiplier}

            See the [mods][mods-link].<!-- translator note -->

            [mods-link]: /wiki/Gameplay/Game_modifier
            """;

        string text = AiText.CleanWikiMarkdown(markdown);

        Assert.Equal("# Hidden\n\nHidden (HD) hides approach circles when AR < 5 .\n\n## Score multiplier\n\nSee the mods.", text);
    }

    [Fact]
    public void WikiSectionsCanBeReadOneByOne()
    {
        string text = AiText.CleanWikiMarkdown("Intro\n\n## Aim\n\nMove.\n\n### Flow\n\nSmooth.\n\n## Speed\n\nTap.");
        IReadOnlyList<AiText.Section> sections = AiText.SplitSections(text);

        Assert.Equal(["", "Aim", "Flow", "Speed"], sections.Select(section => section.Title));
        Assert.Equal("Move.\n\n### Flow\nSmooth.", AiText.FindSection(sections, "aim"));
        Assert.Equal("Tap.", AiText.FindSection(sections, "## Spe"));
        Assert.Null(AiText.FindSection(sections, "Reading"));
    }

    [Fact]
    public void NewsHtmlBecomesPlainText()
    {
        string text = AiText.HtmlToText(
            "<h2>Results</h2><p>Team&nbsp;UZ won &amp; celebrated!</p><ul><li>1st: UZ</li><li>2nd: RU</li></ul><script>x()</script>");

        Assert.Equal("Results\n\nTeam UZ won & celebrated!\n\n- 1st: UZ\n- 2nd: RU", text);
    }

    [Fact]
    public void LongTextIsCutAtAWord()
    {
        string cut = AiText.Truncate(string.Join(' ', Enumerable.Repeat("stream", 2_000)), 100);

        Assert.True(cut.Length <= 100 + " …(обрезано)".Length);
        Assert.EndsWith("stream …(обрезано)", cut);
        Assert.Equal("short", AiText.Truncate("short", 100));
    }

    [Theory]
    [InlineData("https://osu.ppy.sh/wiki/ru/Gameplay/Hit_object#approach", "Gameplay/Hit_object")]
    [InlineData("https://osu.ppy.sh/wiki/en/Game_modifier/Hidden?locale=ru", "Game_modifier/Hidden")]
    [InlineData("Game modifier/Hidden", "Game_modifier/Hidden")]
    [InlineData("/pt-br/People/Tournament_Committee", "People/Tournament_Committee")]
    [InlineData("Skinning", "Skinning")]
    public void WikiPathsAreTakenFromLinks(string input, string expected) =>
        Assert.Equal(expected, Wiki.PagePath(input));

    [Fact]
    public void CommandGuideDocumentsEveryPublicCommandAndNoHiddenOne()
    {
        string guide = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ai-bot-commands.txt"));
        string[] commands = typeof(AiToolbox).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(CommandBase<Message>).IsAssignableFrom(type))
            .Select(type => type.GetField("Commands", BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                ?.GetValue(null) as string[])
            .OfType<string[]>()
            .Select(names => names[0])
            .Distinct()
            .ToArray();

        Assert.NotEmpty(commands);
        foreach (string command in commands.Where(command => !UndocumentedCommands.Contains(command)))
            Assert.Matches($@"(?<![\w/]){System.Text.RegularExpressions.Regex.Escape(command)}(?![\w])", guide);
        foreach (string hidden in UndocumentedCommands)
            Assert.DoesNotMatch($@"(?<![\w/]){System.Text.RegularExpressions.Regex.Escape(hidden)}(?![\w])", guide);
    }
}

public sealed record EchoArgs(string Text, [Range(1, 3)] int Times);

[AiTool("echo", "Repeats the text; fails on 'fail'.")]
public sealed class EchoTool : AiTool<EchoArgs>
{
    protected override Task<object> RunAsync(EchoArgs args, AiToolContext context, CancellationToken cancellationToken) =>
        args.Text == "fail"
            ? throw new HttpRequestException("osu! is down")
            : Task.FromResult<object>(new { Echo = string.Concat(Enumerable.Repeat(args.Text, args.Times)) });
}
