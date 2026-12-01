using Microsoft.Extensions.Logging.Abstractions;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Beatmaps;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Localization.Languages;
using SosuBot.Players;
using SosuBot.Services;
using SosuBot.TelegramHandlers.Commands;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>Whole commands through the reply seam, with their other seams in memory: no Telegram, osu! or database.</summary>
public sealed class CommandTests : IDisposable
{
    private const int OsuBeatmap = 1500550;

    private static readonly ILocalization Language = new English();

    private readonly PPCalculator _official = new();
    private readonly ChatBeatmaps _chats = new();
    private readonly OsuCalcCommand _calc;

    private readonly Players _osu = new();
    private readonly LinkedPlayers _links = new();
    private readonly OsuCompareCommand _compare;

    public CommandTests()
    {
        BeatmapExtended beatmap = FixtureBeatmaps.Describe(OsuBeatmap);
        beatmap.Version = "Insane";
        var evaluator = new PlayEvaluator(_official, new RosuPerformanceCalculator(), new FixtureBeatmaps(),
            NullLogger<PlayEvaluator>.Instance);
        _calc = new OsuCalcCommand(new ScoreHelper(null!), evaluator,
            new BeatmapLookup(new Beatmaps(beatmap), _chats));

        _osu.Add(100, "mrekk", Playmode.Osu, pp: 27_000);
        _osu.Add(200, "whitecat", Playmode.Osu, pp: 25_000);
        _links.Link(TestCommands.SenderId, 100, "mrekk", Playmode.Osu);
        _compare = new OsuCompareCommand(new PlayerLookup(_osu, _links, new TelegramUserDirectory()));
    }

    public void Dispose() => _official.Dispose();

    [Fact]
    public async Task CalcEvaluatesTheChatsLastBeatmapAndRemembersIt()
    {
        _chats.Add(TestCommands.ChatId, OsuBeatmap);

        List<string> replies = await TestCommands.RunAsync(_calc, "/calc 98% HDDT", Language);

        Assert.Equal(RecordingCommandReply.Waiting, replies[0]);
        string card = Assert.Single(replies.Skip(1));
        Assert.Contains("[Insane]", card);
        Assert.Contains("+HDDT", card);
        Assert.Contains("Lazer: ", card);
        Assert.Contains("Stable: ", card);
        Assert.Equal(OsuBeatmap, _chats.LastOf(TestCommands.ChatId));
    }

    [Fact]
    public async Task CalcWithoutABeatmapExplainsTheCommand()
    {
        List<string> replies = await TestCommands.RunAsync(_calc, "/calc 98%", Language);

        Assert.Equal([RecordingCommandReply.Waiting, Language.error_beatmapNotFound + "\n" + Language.calc_usage],
            replies);
    }

    [Fact]
    public async Task CalcWithoutAPlayExplainsTheCommand()
    {
        _chats.Add(TestCommands.ChatId, OsuBeatmap);

        List<string> replies = await TestCommands.RunAsync(_calc, "/calc", Language);

        Assert.Equal([RecordingCommandReply.Waiting, Language.error_baseMessage + "\n" + Language.calc_usage],
            replies);
    }

    [Fact]
    public async Task CompareShowsTheSenderAgainstTheNamedPlayer()
    {
        List<string> replies = await TestCommands.RunAsync(_compare, "/compare whitecat", Language);

        string comparison = Assert.Single(replies.Skip(1));
        Assert.Contains("mrekk", comparison);
        Assert.Contains("whitecat", comparison);
        Assert.Contains(27_000f.ToString("N2") + "pp", comparison);
        Assert.Contains(25_000f.ToString("N2") + "pp", comparison);
    }

    [Fact]
    public async Task CompareWithAnUnknownPlayerSaysSo()
    {
        List<string> replies = await TestCommands.RunAsync(_compare, "/compare nobody", Language);

        Assert.Equal(LocalizationMessageHelper.ErrorSpecificUserNotFound(Language, "nobody"), replies[^1]);
    }

    [Fact]
    public async Task CompareWithoutASecondPlayerExplainsTheCommand()
    {
        List<string> replies = await TestCommands.RunAsync(_compare, "/compare", Language);

        Assert.Equal([RecordingCommandReply.Waiting, Language.command_compare_usage], replies);
    }

    private sealed class Beatmaps(BeatmapExtended beatmap) : IOsuBeatmaps
    {
        public Task<BeatmapExtended?> FindBeatmapAsync(int beatmapId, CancellationToken cancellationToken) =>
            Task.FromResult(beatmapId == beatmap.Id ? beatmap : null);

        public Task<BeatmapsetExtended?> FindBeatmapsetAsync(int beatmapsetId, CancellationToken cancellationToken) =>
            Task.FromResult<BeatmapsetExtended?>(null);
    }

    private sealed class ChatBeatmaps : IChatBeatmaps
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

    private sealed class Players : IOsuPlayerDirectory
    {
        private readonly Dictionary<long, UserExtend> _players = [];

        public void Add(long id, string name, Playmode mode, float pp) => _players[id] = new UserExtend
        {
            Id = (int)id,
            Username = name,
            Playmode = mode.ToRuleset(),
            CountryCode = "JP",
            Statistics = new UserStatistics
                { Pp = pp, HitAccuracy = 99, GlobalRank = 1, CountryRank = 1, PlayTime = 36_000 }
        };

        public Task<UserExtend?> FindByNameAsync(string name, Playmode? mode, CancellationToken cancellationToken) =>
            Task.FromResult(_players.Values.FirstOrDefault(player =>
                string.Equals(player.Username, name, StringComparison.OrdinalIgnoreCase)));

        public Task<UserExtend?> FindByIdAsync(long id, Playmode? mode, CancellationToken cancellationToken) =>
            Task.FromResult(_players.GetValueOrDefault(id));
    }

    private sealed class LinkedPlayers : ILinkedPlayers
    {
        private readonly Dictionary<long, LinkedPlayer> _links = [];

        public void Link(long telegramId, long osuUserId, string osuUsername, Playmode mode) =>
            _links[telegramId] = new LinkedPlayer(telegramId, osuUserId, osuUsername, mode);

        public Task<LinkedPlayer?> FindAsync(long telegramId, CancellationToken cancellationToken) =>
            Task.FromResult(_links.GetValueOrDefault(telegramId));
    }
}
