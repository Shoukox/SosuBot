using SosuBot.Database;
using SosuBot.Database.Database.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class ReplayRenderCommand(ReplayRenderPreparationService preparationService, ReplayRenderWorkflowService workflowService, ReplayRenderPresentationService presentationService, RateLimiterFactory rateLimiterFactory, BotContext database) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/render"];
    public static readonly string Description = "отрендерить osu! реплей";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.RenderCommand;
    private readonly ReplayRenderPreparationService _preparationService = preparationService;
    private readonly ReplayRenderWorkflowService _workflowService = workflowService;
    private readonly ReplayRenderPresentationService _presentationService = presentationService;
    private readonly RateLimiterFactory _rateLimiterFactory = rateLimiterFactory;
    private readonly BotContext _database = database;

    public override async Task<int> GetRateLimitCostAsync() =>
        await _database.OsuUsers.FindAsync(Context.Update.From!.Id) is { } osuUser
            ? RenderLimits.Cost(osuUser.RenderSettings)
            : 1;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        OsuUser? osuUser = await _database.OsuUsers.FindAsync(Context.Update.From!.Id);
        if (osuUser is null)
        {
            await Context.Reply.SendAsync(language.error_userNotSetHimself);
            return;
        }

        await Context.Reply.WaitAsync();
        ReplayRenderPreparationResult preparation = await _preparationService.PrepareMessageAsync(
            Context.BotClient,
            Context.Update,
            osuUser.RenderSettings,
            Context.CancellationToken);
        if (preparation.Request is not { } preparedReplay)
        {
            await _presentationService.EditPreparationFailureAsync(
                Context.BotClient,
                Context.Reply.Message!,
                language,
                preparation);
            return;
        }

        using (preparedReplay)
        {
            RenderSettings renderSettings = ReplayRenderPreparationService.CreateRenderSettings(
                osuUser.RenderSettings,
                preparedReplay);
            ReplayRenderWorkflowResult render = await _workflowService.QueueAndWaitAsync(
                Context.BotClient,
                Context.Reply.Message!,
                language,
                preparedReplay.AutoRequested ? null : preparedReplay.ReplayStream,
                renderSettings,
                $"telegram-user:{Context.Update.From!.Id}",
                preparedReplay.IsRulesetNotStd,
                Context.CancellationToken);
            
            if (!render.Succeeded)
                return;

            await _presentationService.SendVideoAsync(
                Context.BotClient,
                render.StatusMessage,
                render.Job!,
                renderSettings,
                language,
                Context.CancellationToken);
        }
    }
}
