using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Rankings.HttpIO;
using OsuApi.BanchoV2.Models;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;

namespace SosuBot.Shared;

public static class OsuRankings
{
    /// <summary>
    /// A country's performance ranking in a mode, best first: 50 players per request with a second between requests,
    /// so the whole ranking costs many requests. <c>null</c> when osu! does not answer.
    /// </summary>
    /// <param name="count">How many players; <c>null</c> for the whole ranking.</param>
    public static async Task<List<UserStatistics>?> GetCountryPlayersAsync(BanchoApiV2 api, Playmode mode,
        string? countryCode = CountryCode.Uzbekistan, int? count = null, CancellationToken token = default)
    {
        var players = new List<UserStatistics>();
        for (var page = 1; !token.IsCancellationRequested; page++)
        {
            Rankings? ranking = await api.Rankings.GetRanking(mode.ToRuleset(), RankingType.Performance,
                new GetRankingQueryParameters { Country = countryCode, CursorPage = page });
            if (ranking == null)
                return null;

            players.AddRange(ranking.Ranking!);
            if (ranking.Cursor == null || count <= page * 50)
                break;

            await Task.Delay(1000, token);
        }

        return count is { } limit ? players.Take(limit).ToList() : players;
    }
}
