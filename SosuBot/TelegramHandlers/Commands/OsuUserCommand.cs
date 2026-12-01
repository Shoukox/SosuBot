using Microsoft.Extensions.DependencyInjection;
using OsuApi.BanchoV2;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public class OsuUserCommand(ScoreHelper scoreHelper, BanchoApiV2 osuApiV2, BotContext database, PlayerLookup playerLookup, bool includeIdInSearch = false) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/user", "/u"];
    public static readonly string Description = "[user] краткая информация об игроке";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;
    protected readonly BanchoApiV2 _osuApiV2 = osuApiV2;
    protected readonly ScoreHelper _scoreHelper = scoreHelper;
    protected readonly BotContext _database = database;

    /// <summary>A resolved osu! player and the mode the reply should show.</summary>
    protected sealed record UserLookup(UserExtend User, Playmode Playmode);

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        await Context.Reply.WaitAsync();

        if (await LookupUserAsync(language) is not { } lookup)
            return;

        UserExtend user = lookup.User;
        Playmode playmode = lookup.Playmode;

        UserProfileDifferenceTexts differences = await UserHelper.CompareWithLastViewAsync(_database, user, playmode);
        string textToSend = UserProfileText.Of(language, user, playmode, differences);

        await Context.Reply.SendAsync(textToSend, replyMarkup: UserHelper.BuildUserModeKeyboard(user.Id!.Value));
    }

    /// <summary>The hint shown when the command is used without a player it can find.</summary>
    protected virtual string UsageText(ILocalization language) =>
        includeIdInSearch ? language.command_userId_usage : language.command_user_usage;

    /// <summary>
    ///     Finds the player and mode the command is about (see <see cref="PlayerLookup" />).
    ///     On failure the reason becomes the command's reply and <c>null</c> is returned.
    /// </summary>
    protected async Task<UserLookup?> LookupUserAsync(ILocalization language)
    {
        OsuCommandArguments.Player? arguments = OsuCommandArguments.ParsePlayer(Context.Update.Text!);
        if (arguments is null)
        {
            await Context.Reply.SendAsync(UsageText(language));
            return null;
        }

        PlayerLookupResult result = await playerLookup.FindAsync(
            Context.Update.ToPlayerRequest(arguments.Username, arguments.Playmode, numberIsId: includeIdInSearch),
            Context.CancellationToken);
        if (!result.IsFound)
        {
            await Context.Reply.SendAsync(result.ErrorText(language, UsageText(language)));
            return null;
        }

        return new UserLookup(result.Player, result.Mode);
    }
}

