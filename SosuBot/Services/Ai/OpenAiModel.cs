using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI.Responses;
using SosuBot.Configuration;
using SosuBot.Services.Ai.Tools;

#pragma warning disable OPENAI001

namespace SosuBot.Services.Ai;

/// <summary>The OpenAI Responses API behind <see cref="IAiModel" />: streamed rounds with strict-mode tools.</summary>
public sealed class OpenAiModel : IAiModel
{
    private readonly ResponsesClient _client;
    private readonly OpenAiConfiguration _configuration;
    private readonly ILogger<OpenAiModel> _logger;

    public OpenAiModel(IOptions<OpenAiConfiguration> configuration, ILogger<OpenAiModel> logger)
    {
        _configuration = configuration.Value;
        _logger = logger;
        string token = Environment.GetEnvironmentVariable("OPEN_AI_TOKEN") ?? _configuration.Token;
        _client = new ResponsesClient(token);
    }

    public IAiModelSession Start(AiPrompt prompt) => new Session(this, prompt);

    /// <summary>The tools as OpenAI function tools; strict mode makes the model follow the schemas exactly.</summary>
    public static IReadOnlyList<ResponseTool> ToFunctionTools(IEnumerable<AiToolInfo> tools) => tools
        .Select(tool => (ResponseTool)ResponseTool.CreateFunctionTool(tool.Name, BinaryData.FromString(tool.Schema),
            strictModeEnabled: true, functionDescription: tool.Description))
        .ToArray();

    private static string HashUserId(long userId) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"sosubot:{userId}")))[..32].ToLowerInvariant();

    private sealed class Session : IAiModelSession
    {
        private readonly OpenAiModel _model;
        private readonly long _speakerId;
        private readonly IReadOnlyList<ResponseTool> _tools;
        // The whole conversation in OpenAI's items, reasoning and function calls included, as the API wants it back.
        private readonly List<ResponseItem> _items;

        public Session(OpenAiModel model, AiPrompt prompt)
        {
            _model = model;
            _speakerId = prompt.SpeakerId;
            _tools = ToFunctionTools(prompt.Tools);
            _items =
            [
                ResponseItem.CreateDeveloperMessageItem(prompt.Persona),
                ResponseItem.CreateDeveloperMessageItem(prompt.Context)
            ];
            _items.AddRange(prompt.History.Select(turn => turn.FromAssistant
                ? ResponseItem.CreateAssistantMessageItem(turn.Text, [])
                : (ResponseItem)ResponseItem.CreateUserMessageItem(turn.Text)));
            _items.Add(ResponseItem.CreateUserMessageItem(prompt.Message));
        }

        public async Task<AiModelRound> NextRoundAsync(IReadOnlyList<AiToolOutput> outputs,
            Func<string, Task> onTextDelta, bool allowTools, CancellationToken cancellationToken)
        {
            foreach (AiToolOutput output in outputs)
                _items.Add(new FunctionCallOutputResponseItem(output.CallId, output.Output));

            (ResponseResult response, bool incomplete) =
                await StreamAsync(CreateOptions(allowTools), onTextDelta, cancellationToken);
            _items.AddRange(response.OutputItems);

            AiToolCall[] calls = response.OutputItems.OfType<FunctionCallResponseItem>()
                .Select(call => new AiToolCall(call.CallId, call.FunctionName, call.FunctionArguments))
                .ToArray();
            return new AiModelRound(calls, incomplete);
        }

        private CreateResponseOptions CreateOptions(bool allowTools)
        {
            OpenAiConfiguration configuration = _model._configuration;
            var options = new CreateResponseOptions
            {
                Model = configuration.Model,
                MaxOutputTokenCount = configuration.MaxOutputTokens,
                StreamingEnabled = true,
                ParallelToolCallsEnabled = true,
                // The same instructions start every request, so OpenAI can reuse the cached prompt prefix.
                PromptCacheKey = "sosubot-ai-persona",
                SafetyIdentifier = HashUserId(_speakerId)
            };
            // The tools stay listed in every round to keep the cached prefix; the last round just may not call them.
            foreach (ResponseTool tool in _tools)
                options.Tools.Add(tool);
            if (!allowTools)
                options.ToolChoice = ResponseToolChoice.CreateNoneChoice();
            foreach (ResponseItem item in _items)
                options.InputItems.Add(item);

            if (configuration.Temperature is { } temperature)
                options.Temperature = temperature;
            if (!string.IsNullOrWhiteSpace(configuration.Reasoning))
            {
                options.ReasoningOptions = new ResponseReasoningOptions
                {
                    ReasoningEffortLevel = new ResponseReasoningEffortLevel(configuration.Reasoning.Trim())
                };
            }

            return options;
        }

        private async Task<(ResponseResult Response, bool Incomplete)> StreamAsync(CreateResponseOptions options,
            Func<string, Task> onTextDelta, CancellationToken cancellationToken)
        {
            ResponseResult? result = null;
            var incomplete = false;
            await foreach (StreamingResponseUpdate update in
                           (await _model._client.CreateResponseStreamingAsync(options, cancellationToken))
                           .WithCancellation(cancellationToken))
            {
                switch (update)
                {
                    case StreamingResponseOutputTextDeltaUpdate delta:
                        await onTextDelta(delta.Delta);
                        break;
                    case StreamingResponseCompletedUpdate completed:
                        result = completed.Response;
                        break;
                    case StreamingResponseIncompleteUpdate cut:
                        // Out of output tokens: keep what was written.
                        _model._logger.LogWarning("AI reply was cut short: {Reason}",
                            cut.Response?.IncompleteStatusDetails?.Reason);
                        result = cut.Response;
                        incomplete = true;
                        break;
                    case StreamingResponseFailedUpdate failed:
                        throw new InvalidOperationException($"OpenAI failed: {failed.Response?.Error?.Message}");
                    case StreamingResponseErrorUpdate error:
                        throw new InvalidOperationException($"OpenAI error {error.Code}: {error.Message}");
                }
            }

            return (result ?? throw new InvalidOperationException("OpenAI ended the stream without a response."),
                incomplete);
        }
    }
}
