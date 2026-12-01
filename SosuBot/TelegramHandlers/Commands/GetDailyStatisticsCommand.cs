using SosuBot.Shared;
using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using System.Globalization;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public class GetDailyStatisticsCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, BotContext database, ILogger<GetDailyStatisticsCommand> logger) : CommandBase<Message>
{
    protected const string DateFormat = "dd.MM.yyyy";

    public static readonly string[] Commands = ["/daily_stats", "/get"];
    public static readonly string Description = "показать дневную статистику";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;

    private readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    private readonly ILogger<GetDailyStatisticsCommand> _logger = logger;
    private readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        await Context.Reply.WaitAsync();

        string[] parameters = Context.Update.Text!.GetCommandParameters() ?? [];
        string sendText;
        if (parameters.Length == 0 && !UsesImplicitPeriod)
        {
            await Context.Reply.SendAsync(GetUsageText(language));
            return;
        }

        Playmode playmode = Playmode.Osu;
        int modeIndex = Array.FindIndex(parameters, parameter => Modes.TryParse(parameter, out _));
        if (modeIndex >= 0)
        {
            Modes.TryParse(parameters[modeIndex], out playmode);
            parameters = [..parameters[..modeIndex], ..parameters[(modeIndex + 1)..]];
        }

        DateTime? rangeStart;
        DateTime? rangeEnd;
        if (UsesImplicitPeriod)
        {
            if (parameters.Length != 0)
            {
                await Context.Reply.SendAsync(GetUsageText(language));
                return;
            }

            rangeEnd = GetTashkentToday();
            rangeStart = GetImplicitPeriodStart(rangeEnd.Value);
        }
        else if (parameters.Length == 0)
        {
            rangeStart = null;
            rangeEnd = null;
        }
        else if (parameters.Length == 1 && TryParseDateRange(parameters[0], out rangeStart, out rangeEnd))
        {
        }
        else
        {
            await Context.Reply.SendAsync(GetUsageText(language));
            return;
        }

        List<DailyStatistics> dailyStats = rangeStart is { } start && rangeEnd is { } end
            ? _database.DailyStatistics
                .Where(statistics => statistics.DayOfStatistic >= start &&
                                     statistics.DayOfStatistic < end.AddDays(1))
                .OrderBy(statistics => statistics.DayOfStatistic)
                .ThenBy(statistics => statistics.Id)
                .ToList()
            : [_database.DailyStatistics.OrderByDescending(statistics => statistics.Id).FirstOrDefault()!];

        DailyStatistics? aggregatedStats = Aggregate(
            dailyStats.Where(statistics => statistics is not null).ToList(), rangeEnd);
        if (aggregatedStats is null ||
            aggregatedStats.Scores.Count == 0 ||
            aggregatedStats.ActiveUsers.Count == 0 ||
            aggregatedStats.Scores.All(score => score.ScoreJson.ModeInt != (int)playmode))
        {
            sendText = (rangeStart is not null && !UsesImplicitPeriod) ? GetUsageText(language) : language.error_noRecords;
            await Context.Reply.SendAsync(sendText);
            return;
        }

        sendText = await _scoreHelper.GetDailyStatisticsSendText(
            playmode, aggregatedStats, _osuApiV2, language, rangeStart, rangeEnd);
        await Context.Reply.SendAsync(sendText);
    }

    protected virtual bool UsesImplicitPeriod => false;

    protected virtual DateTime GetImplicitPeriodStart(DateTime today) => today;

    protected static DateTime GetTashkentToday() => TashkentTime.Today;

    protected static DateTime StartOfWeek(DateTime date)
    {
        int daysFromMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-daysFromMonday).Date;
    }

    private static bool TryParseDateRange(string text, out DateTime? start, out DateTime? end)
    {
        start = null;
        end = null;
        string[] dates = text.Split('-', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (dates.Length is < 1 or > 2 || !DateTime.TryParseExact(
                dates[0], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedStart))
            return false;

        DateTime parsedEnd = parsedStart;
        if (dates.Length == 2 && !DateTime.TryParseExact(
                dates[1], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedEnd))
            return false;
        if (parsedEnd < parsedStart)
            return false;

        start = parsedStart.Date;
        end = parsedEnd.Date;
        return true;
    }

    private static DailyStatistics? Aggregate(IReadOnlyList<DailyStatistics> statistics, DateTime? rangeEnd)
    {
        if (statistics.Count == 0)
            return null;

        DailyStatistics first = statistics[0];
        return new DailyStatistics
        {
            Id = statistics[^1].Id,
            DayOfStatistic = rangeEnd ?? first.DayOfStatistic,
            CountryCode = first.CountryCode,
            ActiveUsers = statistics.SelectMany(item => item.ActiveUsers).DistinctBy(item => item.UserId).ToList(),
            BeatmapsPlayed = statistics.SelectMany(item => item.BeatmapsPlayed).Distinct().ToList(),
            Scores = statistics.SelectMany(item => item.Scores).DistinctBy(item => item.ScoreId).ToList()
        };
    }

    protected string GetUsageText(ILocalization language)
    {
        DailyStatistics? firstAvailableDate = _database.DailyStatistics
            .Where(statistics => statistics.Scores.Any())
            .OrderBy(statistics => statistics.DayOfStatistic)
            .ThenBy(statistics => statistics.Id)
            .FirstOrDefault();
        DailyStatistics? lastAvailableDate = _database.DailyStatistics
            .Where(statistics => statistics.Scores.Any())
            .OrderByDescending(statistics => statistics.DayOfStatistic)
            .ThenByDescending(statistics => statistics.Id)
            .FirstOrDefault();

        if (firstAvailableDate is null || lastAvailableDate is null)
            return language.command_dailyStats_usage;

        return $"{language.command_dailyStats_usage}\n{language.command_dailyStats_validDateRange.Fill([
            firstAvailableDate.DayOfStatistic.ToString(DateFormat, CultureInfo.InvariantCulture),
            lastAvailableDate.DayOfStatistic.ToString(DateFormat, CultureInfo.InvariantCulture)
        ])}";
    }
}
