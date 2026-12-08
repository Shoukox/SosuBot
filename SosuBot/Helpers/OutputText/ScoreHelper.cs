using SosuBot.Graphics;
using System.Globalization;
using osu.Game.Rulesets.Scoring;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Localization.Languages;
using Mod = OsuApi.BanchoV2.Models.Mod;

namespace SosuBot.Helpers.OutputText;

public class ScoreHelper(CachingHelper cachingHelper)
{
    /// <summary>
    /// A number in the invariant culture, or <paramref name="defaultValue" /> without one. With <paramref name="round" />
    /// false the decimals past the format are cut off instead of rounded. Accuracy, stars and pp of a score go through
    /// <see cref="ScoreFormat" /> instead.
    /// </summary>
    public string GetFormattedNumConsideringNull(double? num, string defaultValue = "—", string format = "N2", bool round = true)
    {
        if (num is not { } value || !double.IsFinite(value)) return defaultValue;

        if (!round)
        {
            int decimalPlaces = char.IsDigit(format[^1]) ? format[^1] - '0' : 2;
            double multiplier = Math.Pow(10, decimalPlaces);
            // Rounding far past the shown digits first keeps 97.27 (stored as 97.26999…) from dropping to 97.26.
            value = Math.Floor(Math.Round(value * multiplier, 3)) / multiplier;
        }

        return value.ToString(format, CultureInfo.InvariantCulture);
    }

    /// <summary>
    ///     Gets a suitable emoji for this mode
    /// </summary>
    /// <param name="playmode"></param>
    /// <returns></returns>
    /// <exception cref="NotImplementedException"></exception>
    public string GetPlaymodeEmoji(Playmode playmode)
    {
        return playmode switch
        {
            Playmode.Osu => "🔵",
            Playmode.Taiko => "🥁",
            Playmode.Catch => "🍎",
            Playmode.Mania => "🎹",
            _ => throw new NotImplementedException()
        };
    }

    public async Task<string> GetDailyStatisticsSendText(Playmode playmode, DailyStatistics dailyStatistics,
        BanchoApiV2 osuApi, ILocalization? language = null,
        DateTime? periodStart = null, DateTime? periodEnd = null)
    {
        language ??= new Russian();

        List<UserEntity> activePlayers = dailyStatistics.ActiveUsers;
        var passedScores = dailyStatistics.Scores.Where(m => m.ScoreJson.ModeInt == (int)playmode).ToList();

        (UserEntity m, ScoreEntity[])[] usersAndTheirScores = activePlayers.Select(m =>
            {
                return (m, passedScores.Where(s => s.ScoreJson.UserId == m.UserId).ToArray());
            })
            .Where(m => m.Item2.Length != 0)
            .OrderByDescending(m => m.Item2.Length)
            .ToArray();

        IGrouping<int, ScoreEntity>[] mostPlayedBeatmaps = passedScores
            .GroupBy(m => m.ScoreJson.BeatmapId!.Value)
            .OrderByDescending(m => m.Count())
            .ToArray();

        var topPpScores = "";
        var count = 0;
        foreach ((UserEntity m, ScoreEntity[]) us in usersAndTheirScores.OrderByDescending(pair => pair.Item2.Max(m => m.ScoreJson.Pp)))
        {
            if (count >= 5) break;

            var modeEmoji = GetPlaymodeEmoji(playmode);
            var scoresOrderedByPp = us.Item2
                .GroupBy(score => score.ScoreJson.BeatmapId)
                .Select(m => m.MaxBy(s => s.ScoreJson.Pp))
                .OrderByDescending(m => m!.ScoreJson.Pp)
                .Select(m => ScoreText.Link(m!.ScoreJson.Id!.Value,
                    $"{GetFormattedNumConsideringNull(m.ScoreJson.Pp, format: "N0")}pp{modeEmoji}"))
                .ToArray();

            var topPpScoresTextForCurrentUser = string.Join(", ", scoresOrderedByPp.Take(3));
            topPpScores +=
                $"{count + 1}. <b>{UserHelper.GetUserProfileUrlWrappedInUsernameString(us.m.UserJson.Id.Value, us.m.UserJson.Username!)}</b> — <i>{topPpScoresTextForCurrentUser}</i>\n";
            count += 1;
        }

        if (string.IsNullOrEmpty(topPpScores)) topPpScores = ":(";

        var topActivePlayers = "";
        count = 0;
        foreach ((UserEntity m, ScoreEntity[]) us in usersAndTheirScores)
        {
            if (count >= 5) break;
            topActivePlayers +=
                $"{count + 1}. <b>{UserHelper.GetUserProfileUrlWrappedInUsernameString(us.m.UserJson.Id.Value, us.m.UserJson.Username!)}</b> — {us.Item2.Length} {language.daily_stats_count_scores}, {language.daily_stats_max_pp} <i>{GetFormattedNumConsideringNull(us.Item2.Max(m => m.ScoreJson.Pp), format: "N0")}pp💪</i>\n";
            count += 1;
        }

        if (string.IsNullOrEmpty(topActivePlayers)) topActivePlayers = ":(";

        var topMostPlayedBeatmaps = "";
        count = 0;
        foreach (IGrouping<int, ScoreEntity>? us in mostPlayedBeatmaps)
        {
            if (count >= 5) break;

            BeatmapExtended? beatmap = await cachingHelper.GetOrCacheBeatmap(us.Key, osuApi);
            BeatmapsetExtended? beatmapsetExtended = await cachingHelper.GetOrCacheBeatmapset(beatmap!.BeatmapsetId!.Value, osuApi);

            topMostPlayedBeatmaps +=
                $"{count + 1}. (<b>{ScoreFormat.Stars(beatmap!.DifficultyRating)}⭐️</b>) <a href=\"{OsuConstants.BaseBeatmapUrl}{beatmap.Id}\">{beatmapsetExtended!.Title.EncodeHtml()} [{beatmap.Version.EncodeHtml()}]</a> — <b>{us.Count()} {language.daily_stats_count_scores}</b>\n";
            count += 1;
        }

        if (string.IsNullOrEmpty(topMostPlayedBeatmaps)) topMostPlayedBeatmaps = ":(";

        var activePlayersCount = usersAndTheirScores.Length;
        var passedScoresCount = passedScores.Count;
        var beatmapsPlayed = usersAndTheirScores.SelectMany(m => m.Item2).DistinctBy(m => m.ScoreJson.BeatmapId).Count();

        DateTime tashkentNow = dailyStatistics.DayOfStatistic;
        string periodText = periodStart is { } start && periodEnd is { } end
            ? $"{start:dd.MM.yyyy HH:mm} - {end:dd.MM.yyyy HH:mm}"
            : $"{tashkentNow:dd.MM.yyyy HH:mm}";
        var sendText = language.send_dailyStatistic.Fill([
            $"{periodText} {language.daily_stats_tashkent_time}",
            $"{activePlayersCount}",
            $"{passedScoresCount}",
            $"{beatmapsPlayed}",
            $"{topPpScores}\n",
            $"{topActivePlayers}\n",
            $"{topMostPlayedBeatmaps}\n"
        ]);

        return sendText;
    }

}
