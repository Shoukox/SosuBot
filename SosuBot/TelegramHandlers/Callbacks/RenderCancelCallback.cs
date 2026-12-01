using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Callbacks;

public class RenderCancelCallback(ReplayRenderService replayRenderService, BotContext database) : CommandBase<CallbackQuery>
{
    public static readonly string Command = "render-cancel";
    private readonly ReplayRenderService _replayRenderService = replayRenderService;
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        var parameters = Context.Update.Data!.Split(' ');
        var jobId = int.Parse(parameters[1]);
        var callbackUserId = Context.Update.From!.Id;

        ReplayRenderService.RenderJob? renderJob = await _replayRenderService.GetRenderJobInfo(jobId);
        if (renderJob == null)
        {
            await Context.Reply.AnswerAsync(language.callback_renderRequestNotFound, showAlert: true);
            return;
        }

        var expectedRequestedBy = $"telegram-user:{callbackUserId}";
        if (!string.Equals(renderJob.RequestedBy, expectedRequestedBy, StringComparison.Ordinal))
        {
            await Context.Reply.AnswerAsync(language.admin_accessDenied, showAlert: true);
            return;
        }

        try
        {
            var cancelled = await _replayRenderService.CancelRender(jobId);
            if (!cancelled)
            {
                await Context.Reply.AnswerAsync(language.error_baseMessage, showAlert: true);
                return;
            }

            await Context.Reply.AnswerAsync(language.render_cancel_success, showAlert: true);
        }
        catch
        {
            await Context.Reply.AnswerAsync(language.error_baseMessage, showAlert: true);
        }
    }
}
