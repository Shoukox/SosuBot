using OsuApi.BanchoV2;
using SosuBot.Database;
using SosuBot.Helpers;
using SosuBot.Players;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuUserIdCommand(ScoreHelper scoreHelper, BanchoApiV2 osuApiV2, BotContext database, PlayerLookup playerLookup)
    : OsuUserCommand(scoreHelper, osuApiV2, database, playerLookup, includeIdInSearch: true)
{
    public new static readonly string[] Commands = ["/userid", "/ui"];
    public new static readonly string Description = "[user_id] найти игрока по точному ID";
}
