using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using System.Text.RegularExpressions;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class RenderSkinSetCommand(ReplayRenderService replayRenderService, BotContext database) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/setskin"];
    public static readonly string Description = "установить скин для рендера";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;
    private readonly ReplayRenderService _replayRenderService = replayRenderService;
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        if ((Context.Update.ReplyToMessage == null || Context.Update.ReplyToMessage.Document == null ||
            Context.Update.ReplyToMessage?.Document.FileName?[^4..] != ".osk") && (Context.Update.Document == null || Context.Update.Document.FileName?[^4..] != ".osk"))
        {
            await Context.Reply.SendAsync(language.render_skin_replyToOskFile);
            return;
        }

        if (Context.Update.ReplyToMessage?.Document?.FileSize >= 157286400)
        {
            await Context.Reply.SendAsync(language.render_skin_maxSize);
            return;
        }

        await Context.Reply.WaitAsync();

        OsuUser? osuUserInDatabase = await _database.OsuUsers.FindAsync(Context.Update.From!.Id);
        if (osuUserInDatabase is null)
        {
            await Context.Reply.SendAsync(language.error_userNotSetHimself);
            return;
        }

        TelegramChat? chatInDatabase = await _database.TelegramChats.FindAsync(Context.Update.Chat.Id);

        Document skin = Context.Update.Document is { FileName: { } sentName } sent && sentName.EndsWith(".osk")
            ? sent
            : Context.Update.ReplyToMessage!.Document!;
        string fileName = skin.FileName!;
        await using MemoryStream skinStream = await Context.BotClient.DownloadDocumentAsync(skin, Context.CancellationToken);
        
        fileName = Regex.Replace(fileName, @"\s+", " ");

        string asciiSkinName = AnyAscii.Transliteration.Transliterate(fileName);
        asciiSkinName = asciiSkinName.Substring(0, asciiSkinName.Length - 4);
        asciiSkinName = asciiSkinName.Substring(0, Math.Min(53, asciiSkinName.Length)) + ".osk";
        ReplayRenderService.SkinUploadResponse? skinUploadResponse = await _replayRenderService.UploadSkin(skinStream, asciiSkinName);
        if (skinUploadResponse is null)
        {
            await Context.Reply.SendAsync(language.render_skin_uploadError);
            return;
        }

        await Context.Reply.SendAsync(language.render_skin_uploadSuccess);
        osuUserInDatabase.RenderSettings.SkinName = asciiSkinName;
        osuUserInDatabase.RememberUploadedSkin(asciiSkinName);
    }
}

