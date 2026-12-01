using SosuBot.Localization;
using SosuBot.Localization.Languages;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>
///     The command pipeline (rate limits) and the command reply (one message, «подождите…» shown long enough), on a
///     recorded Telegram.
/// </summary>
public sealed class CommandPipelineTests
{
    private static readonly ILocalization Language = new English();

    private readonly FakeBotClient _telegram = new();
    private readonly ManualTimeProvider _time = new();

    [Fact]
    public async Task TheFirstReplyAnswersTheCommandAndLaterRepliesEditIt()
    {
        Message command = TestCommands.MessageFrom("/user");
        TelegramCommandReply reply = ReplyTo(command);

        Message first = await reply.SendAsync("first");
        await reply.SendAsync("second");

        SendMessageRequest sent = Assert.Single(_telegram.Sent<SendMessageRequest>());
        Assert.Equal("first", sent.Text);
        Assert.Equal(command.Id, sent.ReplyParameters?.MessageId);
        EditMessageTextRequest edited = Assert.Single(_telegram.Sent<EditMessageTextRequest>());
        Assert.Equal((first.Id, "second"), (edited.MessageId, edited.Text));
        Assert.Empty(_time.Delays);
    }

    [Fact]
    public async Task TheReplyReplacesTheWaitingMessageAfterItWasShownLongEnough()
    {
        TelegramCommandReply reply = ReplyTo(TestCommands.MessageFrom("/user"));

        await reply.WaitAsync();
        Assert.True(reply.IsWaiting);
        _time.Advance(TimeSpan.FromMilliseconds(200));
        await reply.SendAsync("profile");

        SendMessageRequest waiting = Assert.Single(_telegram.Sent<SendMessageRequest>());
        Assert.Equal(Language.waiting, waiting.Text);
        EditMessageTextRequest edited = Assert.Single(_telegram.Sent<EditMessageTextRequest>());
        Assert.Equal("profile", edited.Text);
        Assert.Equal([TimeSpan.FromMilliseconds(300)], _time.Delays);
        Assert.False(reply.IsWaiting);
    }

    [Fact]
    public async Task LongWorkGetsNoExtraDelay()
    {
        TelegramCommandReply reply = ReplyTo(TestCommands.MessageFrom("/bl"));

        await reply.WaitAsync();
        _time.Advance(TimeSpan.FromSeconds(3));
        await reply.SendAsync("leaderboard");
        await reply.SendAsync("leaderboard, updated");

        Assert.Empty(_time.Delays);
    }

    [Fact]
    public async Task APictureReplacesTheWaitingMessage()
    {
        TelegramCommandReply reply = ReplyTo(TestCommands.MessageFrom("/userp"));

        await reply.WaitAsync();
        await reply.SendPhotoAsync(InputFile.FromFileId("card"), "caption");

        EditMessageMediaRequest edited = Assert.Single(_telegram.Sent<EditMessageMediaRequest>());
        Assert.Equal(_telegram.Sent<SendMessageRequest>().Single().Text, Language.waiting);
        Assert.Equal("caption", edited.Media.Caption);
    }

    [Fact]
    public async Task AFileTakesThePlaceOfTheWaitingMessage()
    {
        Message command = TestCommands.MessageFrom("/getskin");
        TelegramCommandReply reply = ReplyTo(command);

        await reply.WaitAsync();
        await reply.SendDocumentAsync(InputFile.FromFileId("skin"));

        Assert.Single(_telegram.Sent<DeleteMessageRequest>());
        SendDocumentRequest document = Assert.Single(_telegram.Sent<SendDocumentRequest>());
        Assert.Equal(command.Id, document.ReplyParameters?.MessageId);
    }

    [Fact]
    public async Task AButtonsReplyEditsTheMessageUnderTheButton()
    {
        Message card = new() { Id = 55, Chat = new Chat { Id = TestCommands.ChatId }, Text = "profile" };
        var button = new CallbackQuery
            { Id = "press", Data = "user 1", From = new User { Id = 1, FirstName = "A" }, Message = card };
        TelegramCommandReply reply =
            TelegramCommandReply.ToButton(_telegram, button, () => Language, _time, CancellationToken.None);

        await reply.SendAsync("profile in taiko");
        await reply.AnswerAsync("done");

        EditMessageTextRequest edited = Assert.Single(_telegram.Sent<EditMessageTextRequest>());
        Assert.Equal(55, edited.MessageId);
        Assert.Equal("done", Assert.Single(_telegram.Sent<AnswerCallbackQueryRequest>()).Text);
        Assert.Empty(_telegram.Sent<SendMessageRequest>());
    }

    [Fact]
    public async Task ACommandHasNoButtonToAnswer()
    {
        TelegramCommandReply reply = ReplyTo(TestCommands.MessageFrom("/user"));

        await reply.AnswerAsync("nothing");

        Assert.Empty(_telegram.Requests);
    }

    [Fact]
    public async Task ACommandWithoutALimitAlwaysRuns()
    {
        var limits = new InMemoryCommandRateLimits { Allowed = 0 };
        var command = new CountingCommand(null);

        await RunAsync(new CommandPipeline(limits), command);

        Assert.Equal(1, command.Runs);
        Assert.Empty(limits.Checks);
    }

    [Fact]
    public async Task ACommandOverItsLimitIsRefusedWithThePolicysText()
    {
        var limits = new InMemoryCommandRateLimits { Allowed = 1 };
        var pipeline = new CommandPipeline(limits);
        var command = new CountingCommand(RateLimiterFactory.RateLimitPolicy.Command);

        RecordingCommandReply first = await RunAsync(pipeline, command);
        RecordingCommandReply second = await RunAsync(pipeline, command);

        Assert.Equal(1, command.Runs);
        Assert.Equal(["ran"], first.Sent);
        Assert.Equal([Language.common_rateLimitSlowDown], second.Sent);
        Assert.All(limits.Checks, check => Assert.Equal(TestCommands.SenderId, check.Key));
    }

    [Fact]
    public async Task ACommandSpendsAsManyUsesAsItCosts()
    {
        var pipeline = new CommandPipeline(new InMemoryCommandRateLimits { Allowed = 4 });
        var command = new CountingCommand(RateLimiterFactory.RateLimitPolicy.RenderCommand, cost: 2);

        for (int i = 0; i < 3; i++)
            await RunAsync(pipeline, command);

        Assert.Equal(2, command.Runs);
    }

    [Fact]
    public async Task RenderLimitsHaveTheirOwnText()
    {
        var pipeline = new CommandPipeline(new InMemoryCommandRateLimits { Allowed = 0 });

        RecordingCommandReply reply =
            await RunAsync(pipeline, new CountingCommand(RateLimiterFactory.RateLimitPolicy.RenderCommand));

        Assert.Equal([Language.replayRender_rateLimit], reply.Sent);
    }

    [Fact]
    public async Task AButtonOverItsLimitIsAnsweredWithTheText()
    {
        var pipeline = new CommandPipeline(new InMemoryCommandRateLimits { Allowed = 0 });
        var callback = new CountingCallback();
        var reply = new RecordingCommandReply();
        var button = new CallbackQuery { Id = "press", Data = "userp 0", From = new User { Id = 7, FirstName = "A" } };

        await pipeline.RunAsync(callback,
            new CommandContext<CallbackQuery>(_telegram, button, reply, () => Language, CancellationToken.None));

        Assert.False(callback.Ran);
        Assert.Equal([(Language.common_rateLimitSlowDown, false)], reply.Answers);
        Assert.Empty(reply.Sent);
    }

    private TelegramCommandReply ReplyTo(Message command) =>
        TelegramCommandReply.ToCommand(_telegram, command, () => Language, _time, CancellationToken.None);

    private static async Task<RecordingCommandReply> RunAsync(CommandPipeline pipeline, CommandBase<Message> command)
    {
        var reply = new RecordingCommandReply();
        await pipeline.RunAsync(command,
            TestCommands.ContextFor(TestCommands.MessageFrom("/test"), reply, Language));
        return reply;
    }

    private sealed class CountingCommand(RateLimiterFactory.RateLimitPolicy? rateLimit, int cost = 1)
        : CommandBase<Message>
    {
        public int Runs { get; private set; }

        public override RateLimiterFactory.RateLimitPolicy? RateLimit => rateLimit;

        public override Task<int> GetRateLimitCostAsync() => Task.FromResult(cost);

        public override async Task ExecuteAsync()
        {
            Runs++;
            await Context.Reply.SendAsync("ran");
        }
    }

    private sealed class CountingCallback : CommandBase<CallbackQuery>
    {
        public bool Ran { get; private set; }

        public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;

        public override Task ExecuteAsync()
        {
            Ran = true;
            return Task.CompletedTask;
        }
    }
}
