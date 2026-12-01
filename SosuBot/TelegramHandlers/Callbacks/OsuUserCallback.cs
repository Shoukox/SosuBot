using Microsoft.Extensions.DependencyInjection;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.TelegramHandlers.Callbacks;

public class OsuUserCallback(ScoreHelper scoreHelper, BotContext database, PlayerLookup playerLookup) : CommandBase<CallbackQuery>
{
    public static readonly string Command = "user";
    private readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        var parameters = Context.Update.Data!.Split(' ');
        if (Modes.FromId(parameters[1]) is not { } playmode) return;
        // A button always names its player: without one the lookup would fall back to whoever clicked.
        PlayerLookupResult? lookup = UserHelper.ParseUserButtonPlayer(parameters[2..]) is { } player
            ? await playerLookup.FindAsync(
                new PlayerRequest(player, playmode, Context.Update.From.Id), Context.CancellationToken)
            : null;
        if (lookup?.Player is not { } user)
        {
            await Context.Reply.AnswerAsync(language.error_userNotFound, showAlert: true);
            return;
        }

        UserProfileDifferenceTexts differences = await UserHelper.CompareWithLastViewAsync(_database, user, playmode);
        string textToSend = UserProfileText.Of(language, user, playmode, differences);

        InlineKeyboardMarkup ik = UserHelper.BuildUserModeKeyboard(user.Id!.Value);

        await Context.Reply.SendAsync(textToSend, replyMarkup: ik);
        await Context.Reply.AnswerAsync();
    }
}

