using OsuApi.BanchoV2.Users.Models;
using SosuBot.Beatmaps;
using SosuBot.Database.Models;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>Which beatmap a command is about: <see cref="BeatmapLookup" /> over in-memory adapters.</summary>
public sealed class BeatmapLookupTests
{
    private const long Chat = 10;
    private const long QuietChat = 11;
    private const long UnknownChat = 12;

    private readonly InMemoryOsuBeatmaps _osu = new();
    private readonly InMemoryChatBeatmaps _chats = new();
    private readonly BeatmapLookup _lookup;

    public BeatmapLookupTests()
    {
        // Set 50: two osu! difficulties and a harder taiko one; set 60 has no difficulties at all.
        _osu.AddSet(50, (501, "osu", 4.2f), (502, "osu", 6.1f), (503, "taiko", 7.5f));
        _osu.AddSet(60);
        _osu.AddBeatmap(700, "mania", 3.3f);

        _chats.Add(Chat, lastBeatmapId: 700);
        _chats.Add(QuietChat, lastBeatmapId: null);

        _lookup = new BeatmapLookup(_osu, _chats);
    }

    private static BeatmapLink Link(string text) => BeatmapLink.Parse(text) ?? throw new ArgumentException(text);

    [Fact]
    public async Task ALinkInTheCommandWinsOverTheReplyAndTheChatsLastBeatmap()
    {
        BeatmapLookupResult result = await _lookup.FindAsync(
            new BeatmapRequest(Chat, Link("https://osu.ppy.sh/b/501"), Link("https://osu.ppy.sh/b/502")));

        Assert.Equal(501, result.Beatmap?.Id);
        Assert.Equal(BeatmapSource.Command, result.Source);
    }

    [Fact]
    public async Task WithoutALinkInTheCommandTheRepliedMessagesLinkCounts()
    {
        BeatmapLookupResult result = await _lookup.FindAsync(
            new BeatmapRequest(Chat, ReplyLink: Link("https://osu.ppy.sh/beatmaps/502")));

        Assert.Equal(502, result.Beatmap?.Id);
        Assert.Equal(BeatmapSource.Reply, result.Source);
    }

    [Fact]
    public async Task WithoutAnyLinkTheChatsLastBeatmapCounts()
    {
        BeatmapLookupResult result = await _lookup.FindAsync(new BeatmapRequest(Chat));

        Assert.Equal(700, result.Beatmap?.Id);
        Assert.Equal(BeatmapSource.ChatLastBeatmap, result.Source);
    }

    [Theory]
    [InlineData(QuietChat)]
    [InlineData(UnknownChat)]
    public async Task WithoutAnyLinkOrLastBeatmapThereIsNoBeatmap(long chatId)
    {
        BeatmapLookupResult result = await _lookup.FindAsync(new BeatmapRequest(chatId));

        Assert.Equal(BeatmapLookupOutcome.NoBeatmap, result.Outcome);
        Assert.Null(result.Beatmap);
    }

    [Theory]
    [InlineData("https://osu.ppy.sh/beatmapsets/50", 503)]
    [InlineData("https://osu.ppy.sh/s/50", 503)]
    [InlineData("https://osu.ppy.sh/beatmapsets/50#osu", 502)]
    [InlineData("https://osu.ppy.sh/beatmapsets/50#taiko", 503)]
    [InlineData("https://osu.ppy.sh/beatmapsets/50#mania", 503)]
    [InlineData("https://osu.ppy.sh/beatmapsets/50#osu/501", 501)]
    public async Task ASetLinkWithoutADifficultyMeansTheHardestInItsMode(string link, int expected)
    {
        BeatmapLookupResult result = await _lookup.FindAsync(new BeatmapRequest(Chat, Link(link)));

        Assert.Equal(expected, result.Beatmap?.Id);
    }

    [Fact]
    public async Task TheSetOfASetLinkComesWithTheBeatmap()
    {
        BeatmapLookupResult fromSet = await _lookup.FindAsync(new BeatmapRequest(Chat, Link("osu.ppy.sh/s/50")));
        BeatmapLookupResult fromBeatmap = await _lookup.FindAsync(new BeatmapRequest(Chat, Link("osu.ppy.sh/b/501")));

        Assert.Equal(50, fromSet.Beatmapset?.Id);
        Assert.Null(fromBeatmap.Beatmapset);
    }

    [Theory]
    [InlineData("https://osu.ppy.sh/b/404")]
    [InlineData("https://osu.ppy.sh/s/404")]
    [InlineData("https://osu.ppy.sh/s/60")]
    public async Task ALinkToNothingIsNotFoundRatherThanTheChatsLastBeatmap(string link)
    {
        BeatmapLookupResult result = await _lookup.FindAsync(new BeatmapRequest(Chat, ReplyLink: Link(link)));

        Assert.Equal(BeatmapLookupOutcome.NotFound, result.Outcome);
        Assert.Null(result.Beatmap);
    }

    [Fact]
    public async Task LookingABeatmapUpDoesNotChangeTheChatsLastBeatmap()
    {
        // /lb used to overwrite it when the replied message had no link.
        await _lookup.FindAsync(new BeatmapRequest(Chat, ReplyLink: Link("https://osu.ppy.sh/b/501")));
        await _lookup.FindAsync(new BeatmapRequest(Chat));

        Assert.Equal(700, _chats.LastOf(Chat));
    }

    [Fact]
    public async Task RememberingMakesABeatmapTheChatsLastAndSkipsUnknownChats()
    {
        await _lookup.RememberAsync(QuietChat, 501);
        await _lookup.RememberAsync(UnknownChat, 501);

        Assert.Equal(501, (await _lookup.FindAsync(new BeatmapRequest(QuietChat))).Beatmap?.Id);
        Assert.Equal(BeatmapLookupOutcome.NoBeatmap, (await _lookup.FindAsync(new BeatmapRequest(UnknownChat))).Outcome);
    }

    [Theory]
    [InlineData("https://osu.ppy.sh/b/123", 123, null, null, null, false)]
    [InlineData("http://osu.ppy.sh/beatmaps/123", 123, null, null, null, false)]
    [InlineData("osu.ppy.sh/beatmaps/123?mode=fruits", 123, null, Playmode.Catch, null, false)]
    [InlineData("https://old.ppy.sh/b/123?m=1", 123, null, Playmode.Taiko, null, false)]
    [InlineData("https://osu.ppy.sh/s/45", null, 45, null, null, false)]
    [InlineData("https://osu.ppy.sh/beatmapsets/45#mania/123", 123, 45, Playmode.Mania, null, false)]
    [InlineData("https://osu.ppy.sh/beatmapsets/45/#fruits/123", 123, 45, Playmode.Catch, null, false)]
    [InlineData("https://osu.ppy.sh/beatmapsets/45#osu", null, 45, Playmode.Osu, null, false)]
    [InlineData("https://osu.ppy.sh/b/123 +HDDT", 123, null, null, "HDDT", false)]
    [InlineData("https://osu.ppy.sh/beatmapsets/45#osu/123+HR-", 123, 45, Playmode.Osu, "HR", true)]
    [InlineData("look at osu.ppy.sh/b/123- please", 123, null, null, null, true)]
    public void LinksAreReadTheWayPeoplePasteThem(string text, int? beatmapId, int? beatmapsetId, Playmode? mode,
        string? mods, bool skipsCard)
    {
        BeatmapLink? link = BeatmapLink.Parse(text);

        Assert.NotNull(link);
        Assert.Equal(beatmapId, link.BeatmapId);
        Assert.Equal(beatmapsetId, link.BeatmapsetId);
        Assert.Equal(mode, link.Mode);
        Assert.Equal(mods, link.Mods);
        Assert.Equal(skipsCard, link.SkipsCard);
    }

    [Theory]
    [InlineData("https://osu.ppy.sh/users/2")]
    [InlineData("https://osu.ppy.sh/scores/osu/123")]
    [InlineData("https://example.com/b/123")]
    [InlineData("123")]
    [InlineData("")]
    public void OtherTextIsNotABeatmapLink(string text) => Assert.Null(BeatmapLink.Parse(text));

    [Fact]
    public void TheLinkIsTakenOutOfTheArguments()
    {
        (BeatmapLink? link, IReadOnlyList<string> remaining) =
            BeatmapLookup.SplitArguments(["mrekk", "https://osu.ppy.sh/b/123", "mode=taiko"]);

        Assert.Equal(123, link?.BeatmapId);
        Assert.Equal(["mrekk", "mode=taiko"], remaining);
        Assert.Equal(["99%", "HDDT"], BeatmapLookup.SplitArguments(["99%", "HDDT"]).Remaining);
    }

    [Fact]
    public void ATelegramCommandCarriesItsHiddenLinkAndTheRepliedMessagesLink()
    {
        Message message = new()
        {
            Chat = new Chat { Id = Chat, Type = ChatType.Group },
            Text = "/calc this 98%",
            Entities = [new MessageEntity { Type = MessageEntityType.TextLink, Offset = 6, Length = 4, Url = "https://osu.ppy.sh/b/501" }],
            ReplyToMessage = new Message
            {
                Caption = "a map https://osu.ppy.sh/s/50",
                CaptionEntities = [new MessageEntity { Type = MessageEntityType.Url, Offset = 6, Length = 23 }]
            }
        };

        (BeatmapRequest request, IReadOnlyList<string> remaining) = message.ToBeatmapRequest(["this", "98%"]);

        Assert.Equal(Chat, request.ChatId);
        Assert.Equal(501, request.CommandLink?.BeatmapId);
        Assert.Equal(50, request.ReplyLink?.BeatmapsetId);
        Assert.Equal(["this", "98%"], remaining);
    }

    [Fact]
    public void TheBeatmapIsNotFoundOrTheUsageIsShown()
    {
        var language = new SosuBot.Localization.Languages.English();

        Assert.Equal(language.error_beatmapNotFound,
            new BeatmapLookupResult(BeatmapLookupOutcome.NotFound).ErrorText(language, "usage"));
        Assert.Equal("usage", new BeatmapLookupResult(BeatmapLookupOutcome.NoBeatmap).ErrorText(language, "usage"));
    }

    private sealed class InMemoryOsuBeatmaps : IOsuBeatmaps
    {
        private readonly Dictionary<int, BeatmapExtended> _beatmaps = [];
        private readonly Dictionary<int, BeatmapsetExtended> _sets = [];

        public void AddBeatmap(int id, string mode, float stars, int? setId = null) =>
            _beatmaps[id] = new BeatmapExtended { Id = id, Mode = mode, DifficultyRating = stars, BeatmapsetId = setId };

        public void AddSet(int id, params (int Id, string Mode, float Stars)[] difficulties)
        {
            foreach ((int beatmapId, string mode, float stars) in difficulties)
                AddBeatmap(beatmapId, mode, stars, id);
            _sets[id] = new BeatmapsetExtended
            {
                Id = id, Beatmaps = difficulties.Select(Beatmap (difficulty) => _beatmaps[difficulty.Id]).ToList()
            };
        }

        public Task<BeatmapExtended?> FindBeatmapAsync(int beatmapId, CancellationToken cancellationToken) =>
            Task.FromResult(_beatmaps.GetValueOrDefault(beatmapId));

        public Task<BeatmapsetExtended?> FindBeatmapsetAsync(int beatmapsetId, CancellationToken cancellationToken) =>
            Task.FromResult(_sets.GetValueOrDefault(beatmapsetId));
    }

    private sealed class InMemoryChatBeatmaps : IChatBeatmaps
    {
        private readonly Dictionary<long, int?> _last = [];

        public void Add(long chatId, int? lastBeatmapId) => _last[chatId] = lastBeatmapId;

        public int? LastOf(long chatId) => _last.GetValueOrDefault(chatId);

        public Task<int?> LastBeatmapIdAsync(long chatId, CancellationToken cancellationToken) =>
            Task.FromResult(_last.GetValueOrDefault(chatId));

        public Task RememberAsync(long chatId, int beatmapId, CancellationToken cancellationToken)
        {
            if (_last.ContainsKey(chatId))
                _last[chatId] = beatmapId;
            return Task.CompletedTask;
        }
    }
}
