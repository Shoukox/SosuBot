using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class RenderSettingsCommand(BotContext database) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/settings"];
    public static readonly string Description = "настройки рендера";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        if (Context.Update.Chat.Id != Context.Update.From?.Id)
        {
            await Context.Reply.SendAsync(language.render_settings_privateOnly);
            return;
        }

        OsuUser? osuUserInDatabase = await _database.OsuUsers.FindAsync(Context.Update.From!.Id);
        if (osuUserInDatabase is null)
        {
            await Context.Reply.SendAsync(language.error_userNotSetHimself);
            return;
        }

        await Context.Reply.SendAsync(language.render_settings_title, replyMarkup: OsuHelper.GetRenderSettingsMarkup(osuUserInDatabase.RenderSettings, language));
    }
}

