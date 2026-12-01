using Microsoft.Extensions.Logging.Abstractions;
using SosuBot.Services.Ai;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>Sonya's reply over model rounds, against a scripted model instead of OpenAI.</summary>
public sealed class AiReplyGeneratorTests
{
    private static readonly AiToolContext Chat = new(-100, PrivateChat: false, SpeakerId: 1, _ => Task.FromResult(true));
    private static readonly AiReplyRequest Request = new("контекст", [new AiTurn(false, "раньше")], "Шахзод: привет", 1);

    [Fact]
    public async Task AReplyWithoutToolsIsTheTextOfOneRound()
    {
        var model = new ScriptedModel(Round.Text("При", "вет!"));
        var texts = new List<string>();

        AiReply reply = await Generate(model, text =>
        {
            texts.Add(text);
            return Task.CompletedTask;
        });

        Assert.Equal(new AiReply("Привет!", Stopped: false), reply);
        // onText always gets everything written so far.
        Assert.Equal(["При", "Привет!"], texts);
        Assert.Equal("персона", model.Prompt!.Persona);
        Assert.Equal("Шахзод: привет", model.Prompt.Message);
        Assert.Contains(model.Prompt.Tools, tool => tool.Name == "echo");
    }

    [Fact]
    public async Task ToolOutputsGoToTheNextRoundByTheirIds()
    {
        var model = new ScriptedModel(
            Round.Text("Сек, гляну").Calling(Call("c1", """{"text":"a","times":1}"""), Call("c2", """{"text":"b","times":2}""")),
            Round.Text("Готово"));

        AiReply reply = await Generate(model);

        Assert.Equal("Сек, гляну\n|||\nГотово", reply.Text);
        Assert.Empty(model.Outputs[0]);
        Assert.Equal([new AiToolOutput("c1", """{"echo":"a"}"""), new AiToolOutput("c2", """{"echo":"bb"}""")],
            model.Outputs[1]);
    }

    [Fact]
    public async Task OnlyRoundsWithTextAreSeparated()
    {
        var model = new ScriptedModel(
            Round.Text().Calling(Call("c1", """{"text":"a","times":1}""")),
            Round.Text("Первое").Calling(Call("c2", """{"text":"a","times":1}""")),
            Round.Text().Calling(Call("c3", """{"text":"a","times":1}""")),
            Round.Text("Второе"));

        AiReply reply = await Generate(model);

        Assert.Equal("Первое\n|||\nВторое", reply.Text);
    }

    [Fact]
    public async Task TheLastRoundMayNotCallTools()
    {
        Round[] rounds = Enumerable.Range(0, AiReplyGenerator.MaxRounds)
            .Select(i => Round.Text(i == AiReplyGenerator.MaxRounds - 1 ? "Вот что нашла" : "")
                .Calling(Call($"c{i}", """{"text":"a","times":1}""")))
            .ToArray();
        var model = new ScriptedModel(rounds);

        AiReply reply = await Generate(model);

        Assert.Equal("Вот что нашла", reply.Text);
        Assert.Equal(Enumerable.Range(0, AiReplyGenerator.MaxRounds).Select(i => i < AiReplyGenerator.MaxRounds - 1),
            model.AllowedTools);
    }

    [Fact]
    public async Task StoppingKeepsWhatWasWritten()
    {
        using var stop = new CancellationTokenSource();
        var model = new ScriptedModel(Round.Text("Сейчас", "посмотрю").StoppingAfter(1, stop));

        AiReply reply = await Generate(model, cancellationToken: stop.Token);

        Assert.Equal(new AiReply("Сейчас", Stopped: true), reply);
    }

    [Fact]
    public async Task ACutShortReplyKeepsItsText()
    {
        var model = new ScriptedModel(Round.Text("Длинный ответ, кото") with { Incomplete = true });

        Assert.Equal(new AiReply("Длинный ответ, кото", Stopped: false), await Generate(model));
    }

    [Fact]
    public async Task AFailingModelIsNotAnAnswer()
    {
        var model = new ScriptedModel(Round.Text("Начала").Failing());

        await Assert.ThrowsAsync<InvalidOperationException>(() => Generate(model));
    }

    private static Task<AiReply> Generate(ScriptedModel model, Func<string, Task>? onText = null,
        CancellationToken cancellationToken = default)
    {
        var generator = new AiReplyGenerator(model,
            new AiToolbox([new EchoTool()], NullLogger<AiToolbox>.Instance),
            new AiPersona(() => "  персона  "),
            NullLogger<AiReplyGenerator>.Instance);
        return generator.GenerateAsync(Request, Chat, onText, cancellationToken);
    }

    private static AiToolCall Call(string id, string arguments) => new(id, "echo", BinaryData.FromString(arguments));

    /// <summary>One scripted model round: text pieces, then tool calls.</summary>
    private sealed record Round(string[] Deltas, AiToolCall[] Calls, bool Incomplete = false)
    {
        public int? StopAfter { get; init; }
        public CancellationTokenSource? Stop { get; init; }
        public bool Fails { get; init; }

        public static Round Text(params string[] deltas) => new(deltas, []);

        public Round Calling(params AiToolCall[] calls) => this with { Calls = calls };

        public Round StoppingAfter(int deltas, CancellationTokenSource stop) => this with { StopAfter = deltas, Stop = stop };

        public Round Failing() => this with { Fails = true };
    }

    /// <summary>A model that plays rounds from a script and records what it was given.</summary>
    private sealed class ScriptedModel(params Round[] rounds) : IAiModel, IAiModelSession
    {
        private int _next;

        public AiPrompt? Prompt { get; private set; }
        public List<IReadOnlyList<AiToolOutput>> Outputs { get; } = [];
        public List<bool> AllowedTools { get; } = [];

        public IAiModelSession Start(AiPrompt prompt)
        {
            Prompt = prompt;
            return this;
        }

        public async Task<AiModelRound> NextRoundAsync(IReadOnlyList<AiToolOutput> outputs,
            Func<string, Task> onTextDelta, bool allowTools, CancellationToken cancellationToken)
        {
            Outputs.Add(outputs);
            AllowedTools.Add(allowTools);
            Round round = rounds[_next++];
            for (var i = 0; i < round.Deltas.Length; i++)
            {
                if (round.StopAfter == i)
                {
                    await round.Stop!.CancelAsync();
                    cancellationToken.ThrowIfCancellationRequested();
                }

                await onTextDelta(round.Deltas[i]);
            }

            if (round.Fails)
                throw new InvalidOperationException("OpenAI failed");

            return new AiModelRound(round.Calls, round.Incomplete);
        }
    }
}
