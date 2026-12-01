using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using SosuBot.Database;
using SosuBot.Helpers;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class GetWeeklyStatisticsCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, BotContext database, ILogger<GetDailyStatisticsCommand> logger)
    : GetDailyStatisticsCommand(osuApiV2, scoreHelper, database, logger)
{
    public new static readonly string[] Commands = ["/weekly_stats"];
    public new static readonly string Description = "показать статистику за текущую неделю";

    protected override bool UsesImplicitPeriod => true;

    protected override DateTime GetImplicitPeriodStart(DateTime today) => StartOfWeek(today);
}
