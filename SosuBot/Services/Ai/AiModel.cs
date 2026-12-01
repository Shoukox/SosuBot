using SosuBot.Services.Ai.Tools;

namespace SosuBot.Services.Ai;

/// <summary>One earlier message of the conversation as the model sees it.</summary>
public sealed record AiTurn(bool FromAssistant, string Text);

/// <summary>Everything a language model is given to answer one message, without provider types.</summary>
/// <param name="Persona">Who the model is and how it talks (<c>developer-prompt.txt</c>).</param>
/// <param name="Context">Facts about the chat and the speaker (time, names, osu! accounts).</param>
/// <param name="History">Earlier chat messages, oldest first.</param>
/// <param name="Message">The message to answer, already formatted with its author.</param>
/// <param name="SpeakerId">Telegram id of the speaker; providers may only see it hashed.</param>
/// <param name="Tools">The tools the model may call.</param>
public sealed record AiPrompt(
    string Persona,
    string Context,
    IReadOnlyList<AiTurn> History,
    string Message,
    long SpeakerId,
    IReadOnlyList<AiToolInfo> Tools);

/// <summary>A tool call the model asked for in a round.</summary>
/// <param name="Id">The provider's id of the call; its output must come back with it.</param>
public sealed record AiToolCall(string Id, string Name, BinaryData Arguments);

/// <summary>What a tool answered to <see cref="AiToolCall" /> <paramref name="CallId" />.</summary>
public sealed record AiToolOutput(string CallId, string Output);

/// <summary>How one model round ended.</summary>
/// <param name="Calls">The tools to call before the next round; empty when the model has answered.</param>
/// <param name="Incomplete">The model ran out of output tokens; the text so far stands.</param>
public sealed record AiModelRound(IReadOnlyList<AiToolCall> Calls, bool Incomplete);

/// <summary>A language model the bot talks to; one conversation per answered message.</summary>
public interface IAiModel
{
    IAiModelSession Start(AiPrompt prompt);
}

/// <summary>
///     One conversation with the model. It keeps the history in the provider's own format (reasoning items, call
///     ids), so callers only deal with text, tool calls and their outputs.
/// </summary>
public interface IAiModelSession
{
    /// <summary>Runs one round: the model reads the outputs of the previous round's calls and writes.</summary>
    /// <param name="outputs">Outputs of every call of the previous round; empty for the first round.</param>
    /// <param name="onTextDelta">Receives the text as it is written, piece by piece.</param>
    /// <param name="allowTools"><c>false</c> forces the model to answer with text only.</param>
    Task<AiModelRound> NextRoundAsync(
        IReadOnlyList<AiToolOutput> outputs,
        Func<string, Task> onTextDelta,
        bool allowTools,
        CancellationToken cancellationToken);
}
