using Microsoft.EntityFrameworkCore;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;

namespace SosuBot.Shared;

/// <summary>What <see cref="DailyScores.AddAsync" /> found new.</summary>
public readonly record struct DailyScoresAdded(int Players, int Scores, int Beatmaps);

/// <summary>
/// The scores of a Tashkent day in the community's daily statistics. The observer fills them from the global score
/// feed as they are set; the admin command <c>/c add-daily-stats-from-last</c> fills gaps from the players' recent
/// scores. Both go through here, so a day counts the same scores either way.
/// </summary>
public static class DailyScores
{
    /// <summary>Whether a score counts for the day: passed, and set on that Tashkent day.</summary>
    public static bool IsOfDay(Score score, DateTime day) =>
        score.Passed != false &&
        !string.Equals(score.Rank, "F", StringComparison.OrdinalIgnoreCase) &&
        score.EndedAt is { } endedAt &&
        TashkentTime.Of(endedAt).Date == day.Date;

    /// <summary>The day's statistics of the community's country; created (and saved) when it is the first score of the day.</summary>
    public static async Task<DailyStatistics> OfDayAsync(BotContext database, DateTime day,
        CancellationToken cancellationToken)
    {
        DailyStatistics? dailyStatistics = await database.DailyStatistics
            .Include(statistics => statistics.ActiveUsers)
            .Where(statistics => statistics.CountryCode == CountryCode.Uzbekistan)
            .Where(statistics => statistics.DayOfStatistic == day.Date)
            .OrderByDescending(statistics => statistics.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (dailyStatistics is not null)
            return dailyStatistics;

        dailyStatistics = new DailyStatistics { CountryCode = CountryCode.Uzbekistan, DayOfStatistic = day.Date };
        database.DailyStatistics.Add(dailyStatistics);
        await database.SaveChangesAsync(cancellationToken);
        return dailyStatistics;
    }

    /// <summary>
    /// Adds the scores with their players to the day: a score or player seen before is updated, the rest are added,
    /// and the player becomes active that day. The caller filters with <see cref="IsOfDay" />, sets the scores'
    /// mode and saves.
    /// </summary>
    public static async Task<DailyScoresAdded> AddAsync(BotContext database, DailyStatistics dailyStatistics,
        IReadOnlyCollection<(Score Score, User Player)> scores, CancellationToken cancellationToken)
    {
        long[] scoreIds = scores.Where(item => item.Score.Id.HasValue).Select(item => item.Score.Id!.Value).Distinct()
            .ToArray();
        Dictionary<long, ScoreEntity> existingScores = await database.ScoreEntity
            .Where(score => scoreIds.Contains(score.ScoreId))
            .ToDictionaryAsync(score => score.ScoreId, cancellationToken);

        int[] playerIds = scores.Select(item => item.Player.Id).OfType<int>().Distinct().ToArray();
        Dictionary<int, UserEntity> existingPlayers = await database.UserEntity
            .Where(user => playerIds.Contains(user.UserId))
            .ToDictionaryAsync(user => user.UserId, cancellationToken);
        HashSet<int> activePlayerIds = dailyStatistics.ActiveUsers.Select(user => user.UserId).ToHashSet();

        int newPlayers = 0, newScores = 0, newBeatmaps = 0;
        foreach ((Score score, User player) in scores)
        {
            if (!score.Id.HasValue || player.Id is not int playerId)
                continue;

            if (existingScores.TryGetValue(score.Id.Value, out ScoreEntity? existingScore))
            {
                existingScore.ScoreJson = score;
                existingScore.DailyStatisticsId ??= dailyStatistics.Id;
            }
            else
            {
                var scoreEntity = new ScoreEntity
                {
                    ScoreId = score.Id.Value,
                    ScoreJson = score,
                    DailyStatisticsId = dailyStatistics.Id
                };
                database.ScoreEntity.Add(scoreEntity);
                existingScores.Add(scoreEntity.ScoreId, scoreEntity);
                newScores++;
            }

            if (!existingPlayers.TryGetValue(playerId, out UserEntity? playerEntity))
            {
                playerEntity = new UserEntity { UserId = playerId, UserJson = player };
                database.UserEntity.Add(playerEntity);
                existingPlayers.Add(playerId, playerEntity);
            }
            else
            {
                playerEntity.UserJson = player;
            }

            if (activePlayerIds.Add(playerId))
            {
                dailyStatistics.ActiveUsers.Add(playerEntity);
                newPlayers++;
            }

            if (score.BeatmapId is { } beatmapId && !dailyStatistics.BeatmapsPlayed.Contains(beatmapId))
            {
                dailyStatistics.BeatmapsPlayed.Add(beatmapId);
                newBeatmaps++;
            }
        }

        return new DailyScoresAdded(newPlayers, newScores, newBeatmaps);
    }
}
