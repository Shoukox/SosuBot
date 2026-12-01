using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Callbacks;

public class RenderStatusCallback(ReplayRenderService replayRenderService, BotContext database) : CommandBase<CallbackQuery>
{
    public static readonly string Command = "render-status";
    private readonly ReplayRenderService _replayRenderService = replayRenderService;
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        var parameters = Context.Update.Data!.Split(' ');
        var jobId = int.Parse(parameters[1]);

        var chatId = Context.Update.Message!.Chat.Id;

        ReplayRenderService.RenderJob? renderJob = await _replayRenderService.GetRenderJobInfo(jobId);
        if (renderJob == null)
        {
            await Context.Reply.AnswerAsync(language.callback_renderRequestNotFound, showAlert: true);
            return;
        }

        string renderProgressText = "???";
        if (renderJob.ProgressPercent < 0)
        {
            if (renderJob.ProgressPercent == -2)
            {
                renderProgressText = language.callback_rendererDownloadingReplay;
            }
            else if (renderJob.ProgressPercent == -1)
            {
                renderProgressText = language.callback_rendererDownloadingBeatmap;
            }
        }
        else if (renderJob.ProgressPercent == 0)
        {
            renderProgressText = language.callback_rendererInitializing;
        }
        else if (renderJob.ProgressPercent is > 0 and <= 0.95)
        {
            renderProgressText = LocalizationMessageHelper.CallbackRenderFinishedPercent(language, $"{renderJob.ProgressPercent:P0}");
        }
        else
        {
            renderProgressText = language.callback_rendererUploadingVideo;
        }
        await Context.Reply.AnswerAsync(renderProgressText, showAlert: true);
    }
}

