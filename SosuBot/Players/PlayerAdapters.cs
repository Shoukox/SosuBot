using System.Globalization;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Clients.Users.HttpIO;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;

namespace SosuBot.Players;

/// <summary>The osu! API v2 as a directory of players.</summary>
public sealed class BanchoOsuPlayerDirectory(BanchoApiV2 osuApi) : IOsuPlayerDirectory
{
    public Task<UserExtend?> FindByNameAsync(string name, Playmode? mode, CancellationToken cancellationToken) =>
        // "@" makes osu! read the key as a username even when it looks like an id.
        GetAsync($"@{name}", mode, cancellationToken);

    public Task<UserExtend?> FindByIdAsync(long id, Playmode? mode, CancellationToken cancellationToken) =>
        GetAsync(id.ToString(CultureInfo.InvariantCulture), mode, cancellationToken);

    private async Task<UserExtend?> GetAsync(string key, Playmode? mode, CancellationToken cancellationToken)
    {
        GetUserResponse? response = await osuApi.Users.GetUser(key, new GetUserQueryParameters(),
            mode?.ToRuleset(), cancellationToken);
        return response?.UserExtend;
    }
}

/// <summary>Linked players stored in the bot's database.</summary>
public sealed class DatabaseLinkedPlayers(BotContext database) : ILinkedPlayers
{
    public async Task<LinkedPlayer?> FindAsync(long telegramId, CancellationToken cancellationToken)
    {
        OsuUser? user = await database.OsuUsers.FindAsync([telegramId], cancellationToken);
        if (user is null || (string.IsNullOrWhiteSpace(user.OsuUsername) && user.OsuUserId <= 0))
            return null;

        return new LinkedPlayer(user.TelegramId, user.OsuUserId > 0 ? user.OsuUserId : null, user.OsuUsername,
            user.OsuMode);
    }
}
