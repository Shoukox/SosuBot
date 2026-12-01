using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SosuBot.TelegramHandlers.Callbacks;

/// <summary>The mode buttons under a /userp picture: redraws it for the chosen mode.</summary>
public sealed class OsuUserPictureCallback(BotContext botContext, PlayerLookup playerLookup, ScoreHelper scoreHelper, UserProfileCardService profileCards) : CommandBase<CallbackQuery>
{
    public static readonly string Command = UserHelper.UserPictureCallbackCommand;
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;

    public override async Task ExecuteAsync()
    {
        string[] parameters = Context.Update.Data!.Split(' ');
        if (parameters[1] == UserHelper.UserPictureShownMode)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        ILocalization language = Context.GetLocalization();
        // Every click draws a picture, unlike the text of /user.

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

        UserProfileDifferenceTexts differences = await UserHelper.CompareWithLastViewAsync(botContext, user, playmode);
        await using MemoryStream picture = await profileCards
            .GenerateAsync(user, playmode, differences, Context.CancellationToken);

        await Context.Reply.SendPhotoAsync(
            new InputFileStream(picture, "profile.png"),
            UserProfileWidget.BuildCaption(user, playmode, scoreHelper),
            UserHelper.BuildUserPictureKeyboard(user.Id!.Value, playmode));
        await Context.Reply.AnswerAsync();
    }
}
