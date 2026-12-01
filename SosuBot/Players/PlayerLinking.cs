using Microsoft.EntityFrameworkCore;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;

namespace SosuBot.Players;

/// <summary>A Telegram user linked to an osu! player, and the player's mode the link was made in.</summary>
public sealed record PlayerLink(UserExtend Player, OsuUser Record, Playmode PlayerMode)
{
    /// <summary>What <c>/set</c> answers: who the user is now, with pp and the default mode.</summary>
    public string Text(ILocalization language) => LocalizationMessageHelper.CommandSet(language,
        UserHelper.GetUserProfileUrlWrappedInUsernameString(Player.Id!.Value, Player.Username!),
        $"{Record.GetPP(PlayerMode):N2}", Record.OsuMode.ToGamemode());
}

/// <summary>
/// Links a Telegram user to an osu! player: <c>/set</c> and the nickname question of <c>/start</c>. A new link takes
/// the player's own mode as the default mode; the change is saved with the rest of the update.
/// </summary>
public static class PlayerLinking
{
    /// <summary>The link, or <c>null</c> when osu! has no player with the nickname.</summary>
    public static async Task<PlayerLink?> LinkAsync(BotContext database, IOsuPlayerDirectory players, long telegramId,
        string nickname, CancellationToken cancellationToken)
    {
        if (await players.FindByNameAsync(nickname.Trim(), null, cancellationToken) is not { Id: not null } user)
            return null;

        Playmode playmode = Modes.Parse(user.Playmode) ?? Playmode.Osu;
        OsuUser? linked = await database.OsuUsers.FirstOrDefaultAsync(m => m.TelegramId == telegramId, cancellationToken);
        if (linked is null)
        {
            linked = new OsuUser
            {
                TelegramId = telegramId,
                OsuUsername = user.Username!,
                OsuUserId = user.Id.Value,
                OsuMode = playmode
            };
            linked.SetPP(user.Statistics!.Pp!.Value, playmode);
            await database.OsuUsers.AddAsync(linked, cancellationToken);
        }
        else
        {
            linked.Update(user, playmode);
        }

        return new PlayerLink(user, linked, playmode);
    }
}
