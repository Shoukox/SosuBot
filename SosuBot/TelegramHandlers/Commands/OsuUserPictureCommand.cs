using OsuApi.BanchoV2.Users.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using OsuApi.BanchoV2;
using SosuBot.Beatmaps;
using SosuBot.Players;
using SosuBot.Database;

namespace SosuBot.TelegramHandlers.Commands;

/// <summary>/user as a picture in the style of the /userw widget, with buttons that switch the game mode.</summary>
public sealed class OsuUserPictureCommand(ScoreHelper scoreHelper, BanchoApiV2 osuApiV2, BotContext database, PlayerLookup playerLookup, UserProfileCardService profileCards)
    : OsuUserCommand(scoreHelper, osuApiV2, database, playerLookup)
{
    public new static readonly string[] Commands = ["/userp"];
    public new static readonly string Description = "[user] профиль игрока картинкой";

    protected override string UsageText(ILocalization language) => language.command_userPicture_usage;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        await Context.Reply.WaitAsync();

        if (await LookupUserAsync(language) is not { } lookup)
            return;

        UserExtend user = lookup.User;
        UserProfileDifferenceTexts differences =
            await UserHelper.CompareWithLastViewAsync(_database, user, lookup.Playmode);

        await using MemoryStream picture = await profileCards
            .GenerateAsync(user, lookup.Playmode, differences, Context.CancellationToken);

        await Context.Reply.SendPhotoAsync(
            new InputFileStream(picture, "profile.png"),
            UserProfileWidget.BuildCaption(user, lookup.Playmode, _scoreHelper),
            UserHelper.BuildUserPictureKeyboard(user.Id!.Value, lookup.Playmode));
    }
}
