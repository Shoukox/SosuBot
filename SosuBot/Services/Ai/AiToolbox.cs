using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SosuBot.Services.Ai.Tools;

namespace SosuBot.Services.Ai;

/// <summary>The chat a tool call was made from and what it may do there.</summary>
/// <param name="ChatId">The Telegram chat the AI answers in.</param>
/// <param name="PrivateChat">The chat is the private chat with the speaker.</param>
/// <param name="SpeakerId">Telegram id of the person the AI answers.</param>
public sealed record AiToolContext(long ChatId, bool PrivateChat, long SpeakerId, Func<string, Task<bool>> ReactAsync);

/// <summary>
///     Sonya's tools: describes them for the model and calls the one the model asks for. A call ends in one of
///     three kinds of error the model can tell apart: invalid arguments (fix the call), the tool's own "not found",
///     and a failed request to osu! or the database.
/// </summary>
public sealed class AiToolbox
{
    private readonly Dictionary<string, (AiToolInfo Info, IAiTool Tool)> _tools;
    private readonly ILogger<AiToolbox> _logger;

    public AiToolbox(IEnumerable<IAiTool> tools, ILogger<AiToolbox> logger)
    {
        _logger = logger;
        (AiToolInfo Info, IAiTool Tool)[] described = tools.Select(tool => (AiToolInfo.Of(tool.GetType()), tool)).ToArray();
        _tools = described.ToDictionary(tool => tool.Item1.Name, tool => tool);
        Definitions = described.Select(tool => tool.Item1).ToArray();
    }

    /// <summary>The tools in the order the model sees them.</summary>
    public IReadOnlyList<AiToolInfo> Definitions { get; }

    public async Task<string> ExecuteAsync(string name, BinaryData arguments, AiToolContext context,
        CancellationToken cancellationToken)
    {
        if (!_tools.TryGetValue(name, out (AiToolInfo Info, IAiTool Tool) tool))
            return Error($"unknown tool {name}");

        if (AiToolArguments.Parse(tool.Info.ArgumentsType, arguments, out string? problem) is not { } parsed)
            return Error($"invalid arguments: {problem}");

        try
        {
            return JsonSerializer.Serialize(await tool.Tool.RunAsync(parsed, context, cancellationToken),
                AiToolFormat.JsonOptions);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "AI tool {Tool} failed", name);
            return Error("the osu! request failed");
        }
    }

    private static string Error(string error) => JsonSerializer.Serialize(new { error }, AiToolFormat.JsonOptions);
}

/// <summary>Every tool Sonya has, registered in a fixed order.</summary>
public static class AiTools
{
    /// <summary>
    ///     The order is part of the cached prompt prefix at OpenAI: keep it stable and add new tools at the end.
    /// </summary>
    public static readonly IReadOnlyList<Type> Types =
    [
        typeof(GetOsuUserTool),
        typeof(GetUserScoresTool),
        typeof(GetBeatmapTool),
        typeof(SearchBeatmapsTool),
        typeof(CalculatePpTool),
        typeof(GetRankingTool),
        typeof(SearchWikiTool),
        typeof(GetWikiPageTool),
        typeof(GetNewsTool),
        typeof(GetNewsPostTool),
        typeof(GetChangelogTool),
        typeof(GetSpotlightsTool),
        typeof(GetBeatmapsetTool),
        typeof(GetBeatmapLeaderboardTool),
        typeof(GetUserBeatmapScoreTool),
        typeof(GetUserActivityTool),
        typeof(GetChatRankingTool),
        typeof(GetBotUserTool),
        typeof(GetBotHelpTool),
        typeof(ReactTool)
    ];

    public static IServiceCollection AddAiTools(this IServiceCollection services)
    {
        services.AddSingleton<AiOsu>();
        foreach (Type type in Types)
            services.AddSingleton(typeof(IAiTool), type);
        services.AddSingleton<AiToolbox>();
        return services;
    }
}
