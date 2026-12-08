using System.Globalization;
using Microsoft.Extensions.Logging;
using SosuBot.Database;
using SosuBot.Database.Database.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.TelegramHandlers.Abstract;
using SosuBot.YouTube;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using static SosuBot.Services.ReplayRenderService;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class PostVideoCommand(ReplayRenderPreparationService preparationService, ReplayRenderWorkflowService workflowService, ReplayRenderPresentationService presentationService, PostVideoArtifactService artifactService, PostVideoUploadService uploads, YouTubeConfiguration youTube, BotContext database, ILogger<PostVideoCommand> logger) : CommandBase<Message>
{
    private const int VideoWidth = 2560;
    private const int VideoHeight = 1440;

    public static readonly string[] Commands = ["/postvideo"];
    public static readonly string Description = "подготовить видео для публикации по score";

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        OsuUser? osuUser = await database.OsuUsers.FindAsync(Context.Update.From!.Id);
        if (osuUser is not { IsAdmin: true })
            return;

        if (!ReplayRenderPreparationService.TryParseScoreLink(
                Context.Update,
                out long scoreId,
                out string scoreLink))
        {
            await Context.Reply.SendAsync(language.postVideo_usage);
            return;
        }

        await Context.Reply.WaitAsync();
        ReplayRenderPreparationResult preparation = await preparationService.PrepareScoreAsync(
            scoreId,
            scoreLink,
            osuUser.RenderSettings,
            Context.CancellationToken);
        if (preparation.Request is not { } preparedReplay)
        {
            await presentationService.EditPreparationFailureAsync(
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
                preparedReplay) with
            {
                VideoWidth = VideoWidth,
                VideoHeight = VideoHeight,
                ShowPP = true,
                HitErrorMeter = true
            };
            ReplayRenderWorkflowResult render = await workflowService.QueueAndWaitAsync(
                Context.BotClient,
                Context.Reply.Message!,
                language,
                preparedReplay.ReplayStream,
                renderSettings,
                $"telegram-postvideo:{Context.Update.From!.Id}",
                preparedReplay.IsRulesetNotStd,
                Context.CancellationToken);
            if (!render.Succeeded)
                return;

            RenderJob job = render.Job!;
            string outputDirectory = PostVideoArtifactService.DirectoryOf(scoreId);
            Directory.CreateDirectory(outputDirectory);

            string? sourceVideoPath = presentationService.ResolveVideoPath(job);
            string outputVideoPath = Path.Combine(outputDirectory, PostVideoArtifactService.VideoFileName);
            if (sourceVideoPath is not null)
            {
                await CopyFileAsync(sourceVideoPath, outputVideoPath, Context.CancellationToken);
            }

            PostVideoArtifacts? artifacts = null;
            try
            {
                artifacts = await artifactService.GenerateAsync(
                    scoreId,
                    preparedReplay.Score!,
                    outputDirectory,
                    renderSettings.SkinName,
                    Context.CancellationToken);
            }
            catch (OperationCanceledException) when (Context.CancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Could not generate postvideo artifacts for score {ScoreId}",
                    scoreId);
            }

            await presentationService.SendVideoAsync(
                Context.BotClient,
                render.StatusMessage,
                job,
                renderSettings,
                language,
                Context.CancellationToken,
                File.Exists(outputVideoPath) ? outputVideoPath : sourceVideoPath);

            if (artifacts is not null)
            {
                await SendArtifactsAsync(artifacts);
                if (File.Exists(outputVideoPath))
                    await AskToUploadAsync(language, scoreId);
            }
        }
    }

    /// <summary>«Upload the video to the channel?» with «Upload» and «No» (<see cref="Callbacks.PostVideoUploadCallback" />).</summary>
    private async Task AskToUploadAsync(ILocalization language, long scoreId)
    {
        if (!uploads.IsConfigured)
        {
            logger.LogInformation("YouTubeConfiguration is not filled in: /postvideo does not offer an upload");
            return;
        }

        var keyboard = new InlineKeyboardMarkup([
        [
            InlineKeyboardButton.WithCallbackData(language.postVideo_youtubeUpload,
                PostVideoUploadService.ButtonData(scoreId, upload: true)),
            InlineKeyboardButton.WithCallbackData(language.postVideo_youtubeNo,
                PostVideoUploadService.ButtonData(scoreId, upload: false))
        ]]);
        try
        {
            await Context.Update.ReplyAsync(Context.BotClient,
                language.postVideo_youtubeQuestion.Fill([youTube.ChannelUrl.Trim().EncodeHtml()]),
                replyMarkup: keyboard);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Could not ask to upload the video of score {ScoreId}", scoreId);
        }
    }

    private async Task SendArtifactsAsync(PostVideoArtifacts artifacts)
    {
        try
        {
            if (artifacts.PreviewPath is { } previewPath && File.Exists(previewPath))
            {
                await using FileStream previewStream = new(
                    previewPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite);
                await Context.Update.ReplyPhotoAsync(
                    Context.BotClient,
                    new InputFileStream(previewStream, "preview.png"),
                    artifacts.Title.EncodeHtml());
            }

            if (File.Exists(artifacts.TitlePath))
            {
                await using FileStream titleStream = new(
                    artifacts.TitlePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite);
                await Context.Update.ReplyDocumentAsync(
                    Context.BotClient,
                    new InputFileStream(titleStream, "title.txt"));
            }

            if (File.Exists(artifacts.DescriptionPath))
            {
                await using FileStream descriptionStream = new(
                    artifacts.DescriptionPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite);
                await Context.Update.ReplyDocumentAsync(
                    Context.BotClient,
                    new InputFileStream(descriptionStream, "description.txt"));
            }
        }
        catch (OperationCanceledException) when (Context.CancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
                logger.LogWarning(
                exception,
                "Could not send postvideo artifacts from {Directory}",
                artifacts.DirectoryPath);
        }
    }

    private static async Task CopyFileAsync(
        string sourcePath,
        string destinationPath,
        CancellationToken cancellationToken)
    {
        if (string.Equals(
                Path.GetFullPath(sourcePath),
                Path.GetFullPath(destinationPath),
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await using FileStream source = new(
            sourcePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite);
        await using FileStream destination = new(
            destinationPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.Read);
        await source.CopyToAsync(destination, cancellationToken);
    }
}
