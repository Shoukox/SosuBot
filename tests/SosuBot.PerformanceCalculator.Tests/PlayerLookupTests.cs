using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers.OutputText;
using SosuBot.Players;
using SosuBot.Services;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Xunit;
using User = Telegram.Bot.Types.User;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>How a command finds its player and mode: <see cref="PlayerLookup" /> over in-memory adapters.</summary>
public sealed class PlayerLookupTests
{
    private const long Sender = 1;
    private const long Friend = 2;
    private const long Stranger = 3;

    private readonly InMemoryOsuPlayers _osu = new();
    private readonly InMemoryLinkedPlayers _links = new();
    private readonly TelegramUserDirectory _telegram = new();
    private readonly PlayerLookup _lookup;

    public PlayerLookupTests()
    {
        _osu.Add(100, "mrekk", Playmode.Osu);
        _osu.Add(200, "whitecat", Playmode.Taiko);
        _osu.Add(300, "Blue Archive", Playmode.Catch);

        _links.Link(Sender, 100, "mrekk", Playmode.Mania);
        _links.Link(Friend, 200, "whitecat", Playmode.Catch);
        _telegram.Remember(new User { Id = Friend, Username = "friend", FirstName = "Friend" });
        _telegram.Remember(new User { Id = Stranger, Username = "stranger", FirstName = "Stranger" });

        _lookup = new PlayerLookup(_osu, _links, _telegram);
    }

    [Fact]
    public async Task WithoutArgumentsTheSendersLinkedPlayerIsShownInTheSavedMode()
    {
        PlayerLookupResult result = await _lookup.FindAsync(new PlayerRequest(null, null, Sender));

        Assert.Equal("mrekk", result.Player?.Username);
        Assert.Equal(Playmode.Mania, result.Mode);
        Assert.Equal(Sender, result.LinkedTelegramId);
    }

    [Fact]
    public async Task ANamedPlayerIsShownInTheirOwnMode()
    {
        PlayerLookupResult result = await _lookup.FindAsync(
            new PlayerRequest(new PlayerTarget.OsuName("WhiteCat"), null, Sender));

        Assert.Equal("whitecat", result.Player?.Username);
        Assert.Equal(Playmode.Taiko, result.Mode);
        Assert.Null(result.LinkedTelegramId);
    }

    [Fact]
    public async Task AnExplicitModeWinsOverTheSavedAndTheOwnMode()
    {
        PlayerLookupResult linked = await _lookup.FindAsync(new PlayerRequest(null, Playmode.Osu, Sender));
        PlayerLookupResult named = await _lookup.FindAsync(
            new PlayerRequest(new PlayerTarget.OsuName("whitecat"), Playmode.Mania, Sender));

        Assert.Equal(Playmode.Osu, linked.Mode);
        Assert.Equal(Playmode.Mania, named.Mode);
        Assert.Equal([Playmode.Osu, Playmode.Mania], _osu.RequestedModes);
    }

    [Fact]
    public async Task ALinkedPlayerIsFoundByIdAfterARename()
    {
        // mrekk renamed to "mrekk2", and somebody else took the old name.
        _osu.Rename(100, "mrekk2");
        _osu.Add(999, "mrekk", Playmode.Osu);

        PlayerLookupResult result = await _lookup.FindAsync(new PlayerRequest(null, null, Sender));

        Assert.Equal(100, result.Player?.Id);
        Assert.Equal("mrekk2", result.Player?.Username);
    }

    [Fact]
    public async Task OldLinksWithoutAnIdAreFoundByUsername()
    {
        _links.Link(Sender, osuUserId: null, "Blue Archive", Playmode.Catch);

        PlayerLookupResult result = await _lookup.FindAsync(new PlayerRequest(null, null, Sender));

        Assert.Equal(300, result.Player?.Id);
    }

    [Fact]
    public async Task AReplyPicksTheLinkedPlayerOfTheRepliedMessagesAuthor()
    {
        PlayerLookupResult result = await _lookup.FindAsync(new PlayerRequest(null, null, Sender, Friend));

        Assert.Equal("whitecat", result.Player?.Username);
        Assert.Equal(Playmode.Catch, result.Mode);
        Assert.Equal(Friend, result.LinkedTelegramId);
    }

    [Theory]
    [InlineData(Stranger)] // has no linked player
    [InlineData(Sender)] // replies to their own message
    public async Task OtherwiseAReplyFallsBackToTheSender(long replyAuthor)
    {
        PlayerLookupResult result = await _lookup.FindAsync(new PlayerRequest(null, null, Sender, replyAuthor));

        Assert.Equal("mrekk", result.Player?.Username);
    }

    [Fact]
    public async Task ANameInTheArgumentsWinsOverAReply()
    {
        PlayerLookupResult result = await _lookup.FindAsync(
            new PlayerRequest(new PlayerTarget.OsuName("Blue Archive"), null, Sender, Friend));

        Assert.Equal(300, result.Player?.Id);
    }

    [Fact]
    public async Task AMentionedUserStandsForTheirLinkedPlayer()
    {
        PlayerLookupResult byUsername = await _lookup.FindAsync(
            new PlayerRequest(new PlayerTarget.TelegramUsername("Friend"), null, Sender));
        PlayerLookupResult byId = await _lookup.FindAsync(
            new PlayerRequest(new PlayerTarget.TelegramUser(Friend, "Friend"), null, Sender));

        Assert.Equal("whitecat", byUsername.Player?.Username);
        Assert.Equal(Playmode.Catch, byUsername.Mode);
        Assert.Equal("whitecat", byId.Player?.Username);
    }

    [Theory]
    [InlineData("stranger")] // known to the bot, but has no linked player
    [InlineData("nobody")] // never seen by the bot
    public async Task AMentionWithoutALinkedPlayerSaysSo(string username)
    {
        PlayerLookupResult result = await _lookup.FindAsync(
            new PlayerRequest(new PlayerTarget.TelegramUsername(username), null, Sender));

        Assert.Equal(PlayerLookupOutcome.MentionNotLinked, result.Outcome);
        Assert.Equal($"@{username}", result.Query);
    }

    [Fact]
    public async Task WithoutANameOrALinkedPlayerTheCommandNeedsAName()
    {
        PlayerLookupResult result = await _lookup.FindAsync(new PlayerRequest(null, null, Stranger, Stranger));

        Assert.Equal(PlayerLookupOutcome.NeedName, result.Outcome);
    }

    [Fact]
    public async Task AnUnknownPlayerIsNotFound()
    {
        PlayerLookupResult result = await _lookup.FindAsync(
            new PlayerRequest(new PlayerTarget.OsuName("nobody"), null, Sender));

        Assert.Equal(PlayerLookupOutcome.NotFound, result.Outcome);
        Assert.Equal("nobody", result.Query);
    }

    [Theory]
    [InlineData("mrekk", false, "name:mrekk")]
    [InlineData("  Blue Archive ", false, "name:Blue Archive")]
    [InlineData("727", false, "name:727")]
    [InlineData("727", true, "id:727")]
    [InlineData("https://osu.ppy.sh/users/7562902", false, "id:7562902")]
    [InlineData("osu.ppy.sh/u/7562902/taiko", false, "id:7562902")]
    [InlineData("https://osu.ppy.sh/users/mrekk/osu", false, "name:mrekk")]
    [InlineData("@friend", false, "telegram:friend")]
    [InlineData("", false, null)]
    [InlineData("@", false, null)]
    public void TheArgumentsAreANameAnIdOrAMention(string text, bool numberIsId, string? expected)
    {
        Assert.Equal(expected, Describe(PlayerTarget.Parse(text, numberIsId)));
    }

    [Fact]
    public void ATextMentionIsTheMentionedUser()
    {
        Message message = new()
        {
            From = new User { Id = Sender, FirstName = "Me" },
            Text = "/user John Smith",
            Entities = [new MessageEntity { Type = MessageEntityType.TextMention, Offset = 6, Length = 10, User = new User { Id = 42, FirstName = "John" } }]
        };

        PlayerRequest request = message.ToPlayerRequest("John Smith", Playmode.Taiko);

        Assert.Equal(new PlayerTarget.TelegramUser(42, "John Smith"), request.Target);
        Assert.Equal(Playmode.Taiko, request.Mode);
        Assert.Equal(Sender, request.SenderId);
    }

    [Fact]
    public void AReplyIsPassedOnOnlyWhereItPicksThePlayer()
    {
        Message message = new()
        {
            From = new User { Id = Sender, FirstName = "Me" },
            Text = "/score",
            ReplyToMessage = new Message { From = new User { Id = Friend, FirstName = "Friend" } }
        };

        Assert.Equal(Friend, message.ToPlayerRequest(null, null).ReplyAuthorId);
        Assert.Null(message.ToPlayerRequest(null, null, replyPicksPlayer: false).ReplyAuthorId);
    }

    [Fact]
    public void TheServiceMessageOfAForumTopicIsNotAReply()
    {
        Message message = new()
        {
            From = new User { Id = Sender, FirstName = "Me" },
            Text = "/user",
            IsTopicMessage = true,
            ReplyToMessage = new Message
            {
                From = new User { Id = Friend, FirstName = "Friend" },
                ForumTopicCreated = new ForumTopicCreated { Name = "osu!" }
            }
        };

        Assert.Null(message.ToPlayerRequest(null, null).ReplyAuthorId);
    }

    [Theory]
    [InlineData(new[] { "#7562902" }, "id:7562902")]
    [InlineData(new[] { "-", "HateP", "-" }, "name:- HateP -")]
    [InlineData(new string[0], null)]
    public void ProfileButtonsCarryAnIdOrAnOldUsername(string[] parts, string? expected)
    {
        Assert.Equal(expected, Describe(UserHelper.ParseUserButtonPlayer(parts)));
        Assert.Equal("user 0 #7562902", UserHelper.BuildUserModeKeyboard(7562902).InlineKeyboard.First().First().CallbackData);
    }

    private static string? Describe(PlayerTarget? target) => target switch
    {
        PlayerTarget.OsuName name => $"name:{name.Name}",
        PlayerTarget.OsuId id => $"id:{id.Id}",
        PlayerTarget.TelegramUsername mention => $"telegram:{mention.Username}",
        PlayerTarget.TelegramUser user => $"telegram#{user.Id}",
        _ => null
    };

    private sealed class InMemoryOsuPlayers : IOsuPlayerDirectory
    {
        private readonly Dictionary<long, (string Name, Playmode Mode)> _players = [];

        public List<Playmode> RequestedModes { get; } = [];

        public void Add(long id, string name, Playmode mode) => _players[id] = (name, mode);

        public void Rename(long id, string name) => _players[id] = (name, _players[id].Mode);

        public Task<UserExtend?> FindByNameAsync(string name, Playmode? mode, CancellationToken cancellationToken) =>
            Task.FromResult(Find(_players.Where(player =>
                string.Equals(player.Value.Name, name, StringComparison.OrdinalIgnoreCase)), mode));

        public Task<UserExtend?> FindByIdAsync(long id, Playmode? mode, CancellationToken cancellationToken) =>
            Task.FromResult(Find(_players.Where(player => player.Key == id), mode));

        private UserExtend? Find(IEnumerable<KeyValuePair<long, (string Name, Playmode Mode)>> matches, Playmode? mode)
        {
            if (mode is { } requested)
                RequestedModes.Add(requested);

            if (!matches.Any())
                return null;

            KeyValuePair<long, (string Name, Playmode Mode)> player = matches.First();
            return new UserExtend
            {
                Id = (int)player.Key,
                Username = player.Value.Name,
                Playmode = player.Value.Mode.ToRuleset()
            };
        }
    }

    private sealed class InMemoryLinkedPlayers : ILinkedPlayers
    {
        private readonly Dictionary<long, LinkedPlayer> _links = [];

        public void Link(long telegramId, long? osuUserId, string osuUsername, Playmode mode) =>
            _links[telegramId] = new LinkedPlayer(telegramId, osuUserId, osuUsername, mode);

        public Task<LinkedPlayer?> FindAsync(long telegramId, CancellationToken cancellationToken) =>
            Task.FromResult(_links.GetValueOrDefault(telegramId));
    }
}
