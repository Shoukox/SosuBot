using SosuBot.Shared;
using SosuBot.Helpers.OutputText;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using osu.Game.Rulesets.Osu.Mods;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Localization.Languages;
using SosuBot.PerformanceCalculator;
using SosuBot.Services;
using SosuBot.Services.Ai;
using SosuBot.TelegramHandlers.Abstract;
using System.Diagnostics;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class CustomCommand(AiChatResponder aiChatResponder, BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, BeatmapsService beatmapsService, BotContext database, ILogger<CustomCommand> logger, IPerformanceCalculator performanceCalculator, ChatModerationService chatModerationService) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/c"];
    public static readonly string Description = "служебные команды администратора";

    private const string MarkdownExamples = """
        *MarkdownV2* \- все возможности форматирования Telegram

        *Жирный текст*
        _Курсивный текст_
        __Подчёркнутый текст__
        ~Зачёркнутый текст~
        ||Спойлер||
        *bold _italic bold ~italic bold strikethrough ||italic bold strikethrough spoiler||~ __underline italic bold___ bold*

        Ссылки и специальные сущности:
        [Ссылка](https://example.com/)
        [Упоминание](tg://user?id=123456789)
        ![👍](tg://emoji?id=5368324170671202286)
        ![22:45 завтра](tg://time?unix=1647531900&format=wDT)
        ![22:45 завтра](tg://time?unix=1647531900&format=t)
        ![22:45 завтра](tg://time?unix=1647531900&format=r)
        ![22:45 завтра](tg://time?unix=1647531900)

        Моноширинный текст:
        `inline fixed-width code`

        Блок кода:
        ```
        pre-formatted fixed-width code block
        ```

        Блок кода с указанием языка:
        ```python
        print("Hello, Telegram!")
        ```

        Обычная цитата:
        >Block quotation started
        >Block quotation continued
        >The last line of the block quotation

        Разворачиваемая цитата:
        **>The expandable block quotation started
        >Expandable block quotation continued
        >Hidden by default part of the expandable block quotation
        >The last line of the expandable block quotation||

        Синтаксис для копирования:
        `*bold text*`
        `_italic text_`
        `__underline__`
        `~strikethrough~`
        `||spoiler||`
        `*bold _italic bold ~italic bold strikethrough ||spoiler||~ __underline italic bold___ bold*`
        `[inline URL](https://www.example.com/)`
        `[inline mention](tg://user?id=123456789)`
        `![👍](tg://emoji?id=5368324170671202286)`
        `![22:45 tomorrow](tg://time?unix=1647531900&format=wDT)`
        `inline fixed-width code`
        `>Block quotation started`
        `**>Expandable block quotation started ...||`

        Экранирование специальных символов:
        \\ \_ \* \[ \] \( \) \~ \` \> \# \+ \- \= \| \{ \} \. \!
        """;

    /// <summary>Every tag of Telegram's rich HTML (Bot API 10.4 sendRichMessage), for /c rich.</summary>
    private const string RichExamples = """
        <u>underlined text</u>, <ins>underlined text</ins>
        <sub>subscript text</sub>
        <sup>superscript text</sup>
        <a name="chapter-1"></a>
        <aside>Pull quote<cite>The Author</cite></aside>
        <details open><summary>Title</summary>Content</details>
        <tg-map lat="41.9" long="12.5" zoom="14"/>
        <tg-collage><img src="https://telegram.org/example/photo.jpg"/><figcaption>Caption<cite>The Author</cite></figcaption></tg-collage>
        <tg-slideshow><img src="https://telegram.org/example/photo.jpg"/><video src="https://telegram.org/example/video.mp4"/><figcaption>Slideshow caption<cite>The Author</cite></figcaption></tg-slideshow>
        <p>Inline buttons:
          <tg-button type="url" style="success" url="https://t.me">url</tg-button>
          <tg-button type="url" url="tg://user?id=777000">user</tg-button>
          <tg-button type="callback_data" style="link" data="callback">callback with the date <tg-time unix="1647531900" format="wDT">22:45 tomorrow</tg-time> and the custom emoji <tg-emoji emoji-id="5368324170671202286">👍</tg-emoji></tg-button>
          <tg-button type="web_app" style="danger" url="https://telegram.org">Mini App (private chats only)</tg-button>
          <tg-button type="login_url" url="https://t.me" forward-text="forward text" request-write-access>login (requires domain set up via @BotFather)</tg-button>
          <tg-button type="switch_inline_query" style="primary" query="inline">inline</tg-button>
          <tg-button type="switch_inline_query_current_chat" query="inline 2">inline 2</tg-button>
          <tg-button type="switch_inline_query_chosen_chat" query="inline 3" allow-user-chats allow-bot-chats allow-group-chats allow-channel-chats>inline 3</tg-button>
          <tg-button type="copy_text" text="...copy">Copy</tg-button>
          <tg-button type="disabled">Disabled</tg-button>
        </p>
        <tg-button-row align="left">
          <tg-button type="url" url="https://t.me">url</tg-button>
          <tg-button type="url" style="success" url="tg://user?id=777000">user</tg-button>
          <tg-button type="callback_data" style="link" data="callback">callback</tg-button>
        </tg-button-row>
        <tg-button-row align="center">
          <tg-button type="web_app" url="https://telegram.org">Mini App (private chats only)</tg-button>
        </tg-button-row>
        <tg-button-row align="center">
          <tg-button type="login_url" style="danger" url="https://t.me" forward-text="forward text" request-write-access>login (requires domain set up via @BotFather)</tg-button>
        </tg-button-row>
        <tg-button-row align="right">
          <tg-button type="switch_inline_query" query="inline">inline</tg-button>
          <tg-button type="switch_inline_query_current_chat" query="inline 2">inline 2</tg-button>
          <tg-button type="switch_inline_query_chosen_chat" query="inline 3" allow-user-chats allow-group-chats allow-channel-chats>inline 3</tg-button>
        </tg-button-row>
        <tg-button-row>
          <tg-button type="copy_text" text="...copy">Copy</tg-button>
          <tg-button type="disabled" style="primary">Disabled</tg-button>
        </tg-button-row>
        """;

    private readonly AiChatResponder _aiChatResponder = aiChatResponder;
    private readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    private readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly BeatmapsService _beatmapsService = beatmapsService;
    private readonly BotContext _database = database;
    private readonly ILogger<CustomCommand> _logger = logger;
    private readonly IPerformanceCalculator _performanceCalculator = performanceCalculator;
    private readonly ChatModerationService _chatModerationService = chatModerationService;

    public override async Task ExecuteAsync()
    {
        // An admin command: like /msg it stays silent for everyone without access, so it does not reveal itself.
        long senderId = Context.Update.From!.Id;
        OsuUser? osuUserInDatabase = await _database.OsuUsers.FindAsync(senderId);
        bool senderIsAdmin = osuUserInDatabase?.IsAdmin == true;
        bool senderIsCreator = ChatModerationService.IsCreator(senderId);
        if (!senderIsAdmin && !senderIsCreator)
        {
            await Context.Reply.SendAsync(Context.GetLocalization().admin_accessDenied);
            return;
        }

        var parameters = Context.Update.Text!.GetCommandParameters()!;
        if (parameters.Length == 0)
        {
            await Context.Reply.SendAsync(Context.GetLocalization().custom_usage);
            return;
        }

        // Chat moderation is intentionally restricted to the creator's exact
        // Telegram ID. Other users with the legacy IsAdmin flag must not be
        // able to acquire moderation powers through /c.
        if (ChatModerationService.IsModerationCommand(parameters[0]))
        {
            if (!senderIsCreator)
                return;

            await _chatModerationService.ExecuteAsync(
                Context.BotClient,
                Context.Update,
                parameters,
                Context.CancellationToken);
            return;
        }

        if (!senderIsAdmin)
            return;

        if (parameters[0].Equals("markdown", StringComparison.OrdinalIgnoreCase))
        {
            await Context.Reply.SendAsync(MarkdownExamples, parseMode: ParseMode.MarkdownV2);
            return;
        }

        if (parameters[0].Equals("rich", StringComparison.OrdinalIgnoreCase))
        {
            await SendRichExamplesAsync();
            return;
        }

        if (parameters[0] == "json")
        {
            var result = JsonConvert.SerializeObject(Context.Update,
                Formatting.Indented,
                new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });

            if (parameters.Length >= 2 && parameters[1] == "text")
                await Context.Reply.SendAsync(result);
            else
                await Context.Reply.SendDocumentAsync(TextHelper.TextToStream(result));
        }
        else if (parameters[0] == "test")
        {
            string path = @"C:\Users\shach\Desktop\ClientRenderer\ClientRenderer\bin\Debug\net10.0\danser\videos\1864ab68a3efbc2bbd5d6cccd631add2.mp4";
            var fileInfo = new FileInfo(path);
            _logger.LogInformation($"Uploading a {fileInfo.Length / 1024 / 1024}mb video file...");
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
            await Context.BotClient.SendVideo(Context.Update.Chat.Id, new InputFileStream(fs));
        }
        else if (parameters[0] == "getuser")
        {
            OsuUser? osuUserInReply = await _database.OsuUsers.FindAsync(Context.Update.ReplyToMessage!.From!.Id);

            var result = JsonConvert.SerializeObject(osuUserInReply,
                Formatting.Indented,
                new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });

            await Context.Reply.SendAsync(result);
        }
        else if (parameters[0] == "countryflag")
        {
            await Context.Reply.SendAsync(UserHelper.CountryCodeToFlag(parameters[1]));
        }
        else if (parameters[0] == "ai")
        {
            // Everything after "ai", line breaks included; a bare "/c ai" in reply to a message asks about it.
            string prompt = Services.Ai.AiChatMemory.ExtractAiCommandPrompt(AiChatMemory.TextWithLinks(Context.Update)!) ?? "";
            await _aiChatResponder.RespondAsync(Context.BotClient, Context.Update, prompt, _database,
                Context.CancellationToken);
        }
        else if (parameters[0] == "slavik")
        {
            ILocalization language = new Russian();
            await Context.Reply.WaitAsync();

            var countPlayersFromRanking = 100;
            var countBestScoresPerPlayer = 200;

            List<UserStatistics>? uzOsuStdUsers = await OsuRankings.GetCountryPlayersAsync(_osuApiV2, Playmode.Osu, count: countPlayersFromRanking);

            Task<GetUserScoresResponse?>[] getBestScoresTask = uzOsuStdUsers!.Select(m =>
                _osuApiV2.Users.GetUserScores(m.User!.Id.Value, ScoreType.Best,
                    new GetUserScoreQueryParameters
                    { Limit = countBestScoresPerPlayer, Mode = Ruleset.Osu })).ToArray();
            await Task.WhenAll(getBestScoresTask);

            Score[] uzBestScores = getBestScoresTask.SelectMany(m => m.Result!.Scores).ToArray();

            (string Key, Score)[] bestScoresByMods = uzBestScores
                .GroupBy(m => "+" + ModsText.Of(m.Mods))
                .Select(m => (m.Key, m.MaxBy(s => s.Pp)!)).OrderByDescending(m => m.Item2.Pp).ToArray();

            var sendText = "";
            foreach ((string Key, Score) pair in bestScoresByMods)
            {
                var lazer = ModsText.ScoredOnStable(pair.Item2.Mods) ? "" : "lazer";
                sendText +=
                    $"{pair.Key} - max. {ScoreText.Link(pair.Item2.Id!.Value, $"{pair.Item2.Pp:N2}pp")}{lazer} by {UserHelper.GetUserProfileUrlWrappedInUsernameString(pair.Item2.UserId!.Value, pair.Item2.User!.Username!)}\n";
            }

            await Context.Reply.SendAsync(sendText, splitValue: "\n");
        }
        else if (parameters[0] == "add-daily-stats-from-last")
        {
            await Context.Reply.WaitAsync();

            // Fills today's statistics from the players' recent scores, by the same rules as the observer.
            DateTime today = TashkentTime.Today;
            DailyStatistics dailyStats = await DailyScores.OfDayAsync(_database, today, Context.CancellationToken);
            var lines = new List<string>();
            foreach (Playmode mode in Enum.GetValues<Playmode>())
            {
                DailyScoresAdded added = await DailyScores.AddAsync(_database, dailyStats,
                    await RecentCountryScoresAsync(mode, today), Context.CancellationToken);
                // Saved per mode: the next mode looks up the players added by this one.
                await _database.SaveChangesAsync(Context.CancellationToken);
                lines.Add($"{mode.ToGamemode()} newUsers: {added.Players} | newScores:{added.Scores} | newBeatmaps:{added.Beatmaps}");
            }

            await Context.Reply.SendAsync(string.Join('\n', lines));
        }
        else if (parameters[0] == "fix-daily-stats")
        {
            ILocalization language = new Russian();
            await Context.Reply.WaitAsync();
            DailyStatistics dailyStatistics = _database.DailyStatistics.OrderBy(m => m.Id).Last();
            var passedStdScores = dailyStatistics.Scores.Where(m => m.ScoreJson.ModeInt == (int)Playmode.Osu).ToList();
            var removed = dailyStatistics.Scores.RemoveAll(m =>
            {
                return passedStdScores.Any(std => std.ScoreId == m.ScoreId && std.ScoreJson.ModeInt != m.ScoreJson.ModeInt && m.ScoreJson.ModeInt != 0);
            });
            /*
             * 23.10.2025 02:00 UTC => alles bis 23.10.2025 07:00 UZ
             */
            DateTime tashkentToday = TashkentTime.Now.Date;
            _logger.LogInformation(tashkentToday.ToString("g"));
            removed += dailyStatistics.Scores.RemoveAll(m =>
                TashkentTime.Of(m.ScoreJson.EndedAt!.Value) < tashkentToday);
            await Context.Reply.SendAsync($"Scores removed: {removed}");
        }
        else if (parameters[0] == "test1")
        {
            int beatmapId = 970048;
            Stopwatch sw = Stopwatch.StartNew();

            int count = 1000;
            Parallel.For(0, count, m =>
            {
                using Stream beatmapFile = _beatmapsService
                    .DownloadOrCacheBeatmapAsync(beatmapId, Context.CancellationToken).GetAwaiter().GetResult();
                _performanceCalculator.CalculatePpAsync(
                    beatmapId,
                    beatmapFile,
                    accuracy: 0.9889,
                    scoreMaxCombo: 1466,
                    scoreMods: [new OsuModClassic()],
                    rulesetId: (int)Playmode.Osu,
                    cancellationToken: Context.CancellationToken).GetAwaiter().GetResult();
            });
            sw.Stop();

            await Context.Reply.SendAsync($"pp calculation of {count} scores: {sw.ElapsedMilliseconds}ms");
        }
        else if (parameters[0] == "fix28112025_distinctscores")
        {
            // this id is raisy
            DailyStatistics lastDbDailyStats = _database.DailyStatistics.OrderBy(m => m.Id).Last();
            int oldCount = lastDbDailyStats.Scores.Count;
            lastDbDailyStats.Scores = lastDbDailyStats.Scores.DistinctBy(m => m.ScoreId).ToList();
            await Context.Reply.SendAsync($"Scores old count: {oldCount}\nScores new count: {lastDbDailyStats.Scores.Count}");
        }
        else if (parameters[0] == "add-from-sqlite")
        {
            await using SqliteConnection sqlite = new SqliteConnection("Data Source=bot.db");
            await sqlite.OpenAsync();
            (int addedOsuUsers, int addedTelegramChats) = (0, 0);

            await using SqliteCommand osuUsersCommand = sqlite.CreateCommand();
            osuUsersCommand.CommandText = "SELECT * FROM OsuUsers";
            await using SqliteDataReader osuUsersReader = await osuUsersCommand.ExecuteReaderAsync();
            while (await osuUsersReader.ReadAsync())
            {
                var telegramId = osuUsersReader.GetInt64(osuUsersReader.GetOrdinal("TelegramId"));
                var osuUserId = osuUsersReader.GetInt64(osuUsersReader.GetOrdinal("OsuUserId"));
                var osuUsername = osuUsersReader.GetString(osuUsersReader.GetOrdinal("OsuUsername"));
                var osuMode =
                    osuUsersReader.GetInt32(osuUsersReader.GetOrdinal("OsuMode")); // or string depending on schema
                var isAdmin =
                    osuUsersReader.GetBoolean(
                        osuUsersReader.GetOrdinal("IsAdmin")); // only works if column type is boolean
                var stdPp = osuUsersReader.GetDouble(osuUsersReader.GetOrdinal("StdPPValue"));
                var taikoPp = osuUsersReader.GetDouble(osuUsersReader.GetOrdinal("TaikoPPValue"));
                var catchPp = osuUsersReader.GetDouble(osuUsersReader.GetOrdinal("CatchPPValue"));
                var maniaPp = osuUsersReader.GetDouble(osuUsersReader.GetOrdinal("ManiaPPValue"));

                if (_database.OsuUsers.FirstOrDefault(m => m.TelegramId == telegramId) is { } osuUser)
                {
                    osuUser.OsuUserId = osuUserId;
                    osuUser.OsuUsername = osuUsername;
                    osuUser.OsuMode = (Playmode)osuMode;
                    osuUser.StdPPValue = stdPp;
                    osuUser.TaikoPPValue = taikoPp;
                    osuUser.CatchPPValue = catchPp;
                    osuUser.ManiaPPValue = maniaPp;
                }
                else
                {
                    osuUser = new Database.Models.OsuUser()
                    {
                        TelegramId = telegramId,
                        OsuUserId = osuUserId,
                        OsuUsername = osuUsername,
                        OsuMode = (Playmode)osuMode,
                        StdPPValue = stdPp,
                        TaikoPPValue = taikoPp,
                        CatchPPValue = catchPp,
                        ManiaPPValue = maniaPp
                    };
                    _database.OsuUsers.Add(osuUser);
                    addedOsuUsers += 1;
                }

                await _database.SaveChangesAsync();
            }

            await using SqliteCommand telegramChatsCommand = sqlite.CreateCommand();
            telegramChatsCommand.CommandText = "SELECT * FROM TelegramChats";
            await using SqliteDataReader telegramChatsReader = await telegramChatsCommand.ExecuteReaderAsync();
            while (await telegramChatsReader.ReadAsync())
            {
                var chatId = telegramChatsReader.GetInt64(telegramChatsReader.GetOrdinal("ChatId"));
                var chatMembers = telegramChatsReader.GetValue(telegramChatsReader.GetOrdinal("ChatMembers"));
                var excl = telegramChatsReader.GetValue(telegramChatsReader.GetOrdinal("ExcludeFromChatstats"));
                var lastBeatmapId = telegramChatsReader.GetValue(telegramChatsReader.GetOrdinal("LastBeatmapId"));

                List<long>? parsedChatMembers;
                if (chatMembers is DBNull || chatMembers.ToString()!.Length == 2) parsedChatMembers = null;
                else
                    parsedChatMembers = ((string)chatMembers).Replace("[", "").Replace("]", "").Split(',')
                        .Select(long.Parse).ToList();

                List<long>? parsedExcl;
                if (excl is DBNull || excl.ToString()!.Length == 2) parsedExcl = null;
                else
                    parsedExcl = ((string)excl).Replace("[", "").Replace("]", "").Split(',').Select(long.Parse)
                        .ToList();

                int? parsedLastBeatmapId;
                if (lastBeatmapId is DBNull || lastBeatmapId.ToString()!.Length == 2) parsedLastBeatmapId = null;
                else parsedLastBeatmapId = lastBeatmapId is DBNull ? null : Convert.ToInt32(lastBeatmapId);

                if (_database.TelegramChats.FirstOrDefault(m => m.ChatId == chatId) is { } tgChat)
                {
                    tgChat.ChatMembers = parsedChatMembers;
                    tgChat.ExcludeFromChatstats = parsedExcl;
                    tgChat.LastBeatmapId = parsedLastBeatmapId;
                }
                else
                {
                    tgChat = new Database.Models.TelegramChat()
                    {
                        ChatId = chatId,
                        ChatMembers = parsedChatMembers,
                        ExcludeFromChatstats = parsedExcl,
                        LastBeatmapId = parsedLastBeatmapId
                    };
                    _database.TelegramChats.Add(tgChat);
                    addedTelegramChats += 1;
                }

                await _database.SaveChangesAsync();
            }

            await Context.Reply.SendAsync($"Added osuUsers: {addedOsuUsers}\nAdded telegramChats: {addedTelegramChats}");
        }
        else if (parameters[0] == "fix-daily-stats19122025")
        {
            ILocalization language = new Russian();
            await Context.Reply.WaitAsync();

            var scores = _database.ScoreEntity.ToList();
            foreach (ScoreEntity? score in scores)
            {
                score.ScoreId = score.ScoreJson.Id!.Value;
            }

            var users = _database.UserEntity.ToList();
            foreach (UserEntity? user in users)
            {
                user.UserId = user.UserJson.Id!.Value;
            }

            await Context.Reply.SendAsync($"Done");
        }
        else if (parameters[0] == "test2912")
        {
            long goal = -1001384452437;
            long from = -1002693455476;

            TelegramChat? chatGoal = _database.TelegramChats.Find(goal);
            TelegramChat? chatFrom = _database.TelegramChats.Find(from);

            chatGoal!.ChatMembers = chatFrom!.ChatMembers;
            chatGoal.ExcludeFromChatstats = chatFrom.ExcludeFromChatstats;
        }
        else if (parameters[0] == "remove_left_chatmembers")
        {
            ILocalization language = new Russian();
            await Context.Reply.WaitAsync();

            var chats = _database.TelegramChats.Where(m => m.ChatMembers != null && m.ChatId < 0).ToList();
            var chatsToDelete = new List<TelegramChat>();
            foreach (TelegramChat? chat in chats)
            {
                var usersToDelete = new List<long>();
                foreach (var member in chat.ChatMembers!)
                {
                    try
                    {
                        if (await Context.BotClient.GetChatMember(chat.ChatId, member) is { IsInChat: false })
                        {
                            usersToDelete.Add(member);
                        }
                    }
                    catch (ApiRequestException ex) when (ex.Message.Contains("chat not found") || ex.Message.Contains("PARTICIPANT_ID_INVALID"))
                    {
                        chatsToDelete.Add(chat);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error");
                    }
                    await Task.Delay(500);
                }

                chat.ChatMembers.RemoveAll(m => usersToDelete.Contains(m));
            }
            _database.TelegramChats.RemoveRange(chatsToDelete);

            await _database.SaveChangesAsync();
            await Context.Reply.SendAsync($"Done");
        }
        else if (parameters[0] == "fix_user_entities10012026")
        {
            var usersDatabase = new UserStatisticsCacheDatabase(_osuApiV2);
            foreach (UserEntity userEntity in _database.UserEntity)
            {
                UserStatistics? ue = (await usersDatabase.GetUserStatistics(userEntity.UserId));
                if (ue is null)
                {
                    _database.UserEntity.Remove(userEntity);
                }
                else
                {
                    userEntity.UserJson = (await usersDatabase.GetUserStatistics(userEntity.UserId))!.User!;
                }
            }
            await _database.SaveChangesAsync();
        }
        else if (parameters[0] == "fix_lang0103")
        {
            ILocalization language = new Russian();
            await Context.Reply.WaitAsync();
            foreach (TelegramChat chat in _database.TelegramChats)
            {
                chat.LanguageCode = Localization.Language.Russian;
            }
            await _database.SaveChangesAsync();
            await Context.Reply.SendAsync($"Done");
        }
        else if (parameters[0] == "remove_left_chatmembers")
        {
            ILocalization language = new Russian();
            await Context.Reply.WaitAsync();

            foreach (TelegramChat chat in _database.TelegramChats)
            {
                if (chat.ChatMembers is null) continue;
                foreach(long member in chat.ChatMembers)
                {
                    try
                    {
                        if (await Context.BotClient.GetChatMember(chat.ChatId, member) is { IsInChat: false })
                        {
                            chat.ChatMembers.Remove(member);
                        }
                    }
                    catch (ApiRequestException ex) when (ex.Message.Contains("chat not found") || ex.Message.Contains("PARTICIPANT_ID_INVALID"))
                    {
                        _database.TelegramChats.Remove(chat);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error");
                    }
                    await Task.Delay(500);
                }
            }

            await _database.SaveChangesAsync();
            await Context.Reply.SendAsync($"Done");
        }
    }

    /// <summary>Sends <see cref="RichExamples" /> as a rich message; shows Telegram's error if it refuses.</summary>
    private async Task SendRichExamplesAsync()
    {
        try
        {
            await Context.BotClient.SendRichMessage(Context.Update.Chat.Id, new InputRichMessage { Html = RichExamples },
                replyParameters: new ReplyParameters { MessageId = Context.Update.MessageId },
                cancellationToken: Context.CancellationToken);
        }
        catch (ApiRequestException exception)
        {
            _logger.LogWarning(exception, "[/c rich] Telegram refused the rich message");
            await Context.Reply.SendAsync(Context.GetLocalization().custom_richFailed.Fill([exception.Message.EncodeHtml()!]));
        }
    }

    /// <summary>Today's passed scores of the community's players in a mode, from their recent scores.</summary>
    private async Task<List<(Score Score, OsuApi.BanchoV2.Users.Models.User Player)>> RecentCountryScoresAsync(Playmode mode, DateTime day)
    {
        List<UserStatistics> players =
            await OsuRankings.GetCountryPlayersAsync(_osuApiV2, mode, token: Context.CancellationToken) ?? [];
        var scores = new List<(Score Score, OsuApi.BanchoV2.Users.Models.User Player)>();
        for (var i = 0; i < players.Count; i++)
        {
            if (i > 0 && i % 100 == 0)
                await Task.Delay(10_000, Context.CancellationToken);

            OsuApi.BanchoV2.Users.Models.User player = players[i].User!;
            GetUserScoresResponse? recent = await _osuApiV2.Users.GetUserScores(player.Id!.Value, ScoreType.Recent,
                new GetUserScoreQueryParameters { Limit = 200, Mode = mode.ToRuleset(), IncludeFails = 0 });
            foreach (Score score in recent?.Scores ?? [])
            {
                if (DailyScores.IsOfDay(score, day))
                    scores.Add((score with { ModeInt = (int)mode }, player));
            }
        }

        return scores;
    }
}
