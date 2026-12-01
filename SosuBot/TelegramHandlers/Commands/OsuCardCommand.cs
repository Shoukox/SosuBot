using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Players;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using System.Globalization;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuCardCommand(PlayerLookup playerLookup, OsuCardService cardService) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/osucard"];
    public static readonly string Description = "[user] [mode] карточка навыков игрока osu!";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        
        OsuCommandArguments.Player? arguments = OsuCommandArguments.ParsePlayer(Context.Update.Text!);
        if (arguments is null)
        {
            await Context.Reply.SendAsync(language.osuCard_usage);
            return;
        }
        
        await Context.Reply.WaitAsync();
        PlayerLookupResult lookup = await playerLookup.FindAsync(
            Context.Update.ToPlayerRequest(arguments.Username, arguments.Playmode), Context.CancellationToken);
        if (lookup.Player is not { } user)
        {
            await Context.Reply.SendAsync(lookup.ErrorText(language, language.osuCard_usage));
            return;
        }

        Playmode playmode = lookup.Mode;
        OsuCardGenerationResult result = await cardService.GenerateAsync(user, playmode,
            Context.CancellationToken);
        if (result.Failure == OsuCardGenerationFailure.NoScores)
        {
            await Context.Reply.SendAsync(language.error_noBestScores);
            return;
        }
        
        if (result.Failure != OsuCardGenerationFailure.None || result.Image is null || result.Skills is null)
        {
            await Context.Reply.SendAsync(language.osuCard_calculationFailed);
            return;
        }
        
        string caption = language.osuCard_caption.Fill([
            user.Username!.EncodeHtml()!,
            playmode.ToGamemode(),
            result.Skills.CalculatedScores.ToString(CultureInfo.InvariantCulture),
            result.RequestedScores.ToString(CultureInfo.InvariantCulture)
        ]);
        
        using MemoryStream image = new(result.Image, writable: false);
        await Context.Reply.SendPhotoAsync(new InputFileStream(image, "osucard.png"), caption);
    }

}
