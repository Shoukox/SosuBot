using System.Text;
using Microsoft.Extensions.Logging;

namespace SosuBot.Services.Ai;

/// <param name="Context">Facts about the chat and the speaker (time, names, osu! accounts).</param>
/// <param name="History">Earlier chat messages, oldest first.</param>
/// <param name="Message">The message to answer, already formatted with its author.</param>
/// <param name="SpeakerId">Telegram id of the speaker; sent to the model provider only as a hash.</param>
public sealed record AiReplyRequest(string Context, IReadOnlyList<AiTurn> History, string Message, long SpeakerId);

/// <param name="Text">
///     Everything Sonya wrote; parts meant as separate messages are split by
///     <see cref="AiReplyGenerator.MessageSeparator" />.
/// </param>
/// <param name="Stopped">The user stopped the generation; <paramref name="Text" /> is what was written by then.</param>
public sealed record AiReply(string Text, bool Stopped);

/// <summary>Who Sonya is: the persona prompt the model reads before anything else.</summary>
public sealed class AiPersona(Func<string> read)
{
    private readonly Lazy<string> _text = new(() => read().Trim());

    public string Text => _text.Value;

    public static AiPersona FromFile() =>
        new(() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "developer-prompt.txt")));
}

/// <summary>
///     Writes Sonya's reply to one message: runs model rounds, calls the tools the model asks for and feeds their
///     outputs into the next round, until the model answers. The last allowed round is without tools, so she always
///     ends with words. Text written before a tool call ("one sec, checking") becomes its own message.
/// </summary>
public sealed class AiReplyGenerator(
    IAiModel model,
    AiToolbox toolbox,
    AiPersona persona,
    ILogger<AiReplyGenerator> logger)
{
    /// <summary>The model separates messages it wants to send one after another with this marker.</summary>
    public const string MessageSeparator = "|||";

    /// <summary>Model rounds per reply; the last one may not call tools.</summary>
    public const int MaxRounds = 6;

    /// <param name="onText">Receives the whole text written so far each time it grows.</param>
    /// <param name="cancellationToken">Cancelling it stops the generation and returns what was written.</param>
    public async Task<AiReply> GenerateAsync(AiReplyRequest request, AiToolContext toolContext,
        Func<string, Task>? onText, CancellationToken cancellationToken)
    {
        IAiModelSession session = model.Start(new AiPrompt(persona.Text, request.Context, request.History,
            request.Message, request.SpeakerId, toolbox.Definitions));

        var text = new StringBuilder();
        IReadOnlyList<AiToolOutput> outputs = [];
        try
        {
            for (var round = 0; round < MaxRounds; round++)
            {
                // The separator goes in with the round's first words, so a round without text leaves none behind.
                bool startsMessage = text.Length > 0;
                AiModelRound result = await session.NextRoundAsync(outputs, async delta =>
                {
                    if (delta.Length == 0)
                        return;
                    if (startsMessage)
                    {
                        text.Append('\n').Append(MessageSeparator).Append('\n');
                        startsMessage = false;
                    }

                    text.Append(delta);
                    if (onText is not null)
                        await onText(text.ToString());
                }, allowTools: round < MaxRounds - 1, cancellationToken);

                if (result.Incomplete)
                    logger.LogWarning("AI reply was cut short in round {Round}", round + 1);
                if (result.Calls.Count == 0)
                    break;

                outputs = await RunToolsAsync(result.Calls, toolContext, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new AiReply(text.ToString().Trim(), Stopped: true);
        }

        return new AiReply(text.ToString().Trim(), Stopped: false);
    }

    private async Task<IReadOnlyList<AiToolOutput>> RunToolsAsync(IReadOnlyList<AiToolCall> calls,
        AiToolContext toolContext, CancellationToken cancellationToken)
    {
        // One after another: reactions and outputs keep the order the model asked for.
        var outputs = new List<AiToolOutput>(calls.Count);
        foreach (AiToolCall call in calls)
        {
            logger.LogInformation("AI calls {Tool} {Arguments}", call.Name, call.Arguments);
            string output = await toolbox.ExecuteAsync(call.Name, call.Arguments, toolContext, cancellationToken);
            outputs.Add(new AiToolOutput(call.Id, output));
        }

        return outputs;
    }
}
