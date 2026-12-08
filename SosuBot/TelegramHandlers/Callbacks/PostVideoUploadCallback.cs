using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Callbacks;

/// <summary>
/// The answer to «upload the video to the channel?» after /postvideo: «Upload» sends the video to YouTube and puts its
/// link in place of the question, «No» leaves it. Like /postvideo, it does nothing for those who are not admins.
/// </summary>
public sealed class PostVideoUploadCallback(PostVideoUploadService uploads, BotContext database)
    : CommandBase<CallbackQuery>
{
    public static readonly string Command = PostVideoUploadService.CallbackCommand;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        OsuUser? osuUser = await database.OsuUsers.FindAsync(Context.Update.From.Id);
        if (osuUser is not { IsAdmin: true } || PostVideoUploadService.ParseButton(Context.Update.Data) is not
                ({ } scoreId, var upload))
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        if (!upload)
        {
            await Context.Reply.SendAsync(language.postVideo_youtubeDeclined);
            await Context.Reply.AnswerAsync();
            return;
        }

        // The upload takes minutes: the button is answered first, and the question gives way to the progress.
        await Context.Reply.AnswerAsync();
        await Context.Reply.SendAsync(language.postVideo_youtubeUploading);
        PostVideoUpload result = await uploads.UploadAsync(scoreId, Context.CancellationToken);
        await Context.Reply.SendAsync(Text(language, result));
    }

    public static string Text(ILocalization language, PostVideoUpload result) => result.Outcome switch
    {
        PostVideoUploadOutcome.Uploaded when result.Error is { } thumbnailError =>
            language.postVideo_youtubeUploaded.Fill([result.Url!]) + "\n" +
            language.postVideo_youtubeThumbnailFailed.Fill([thumbnailError.EncodeHtml()]),
        PostVideoUploadOutcome.Uploaded => language.postVideo_youtubeUploaded.Fill([result.Url!]),
        PostVideoUploadOutcome.AlreadyUploaded => language.postVideo_youtubeAlreadyUploaded.Fill([result.Url ?? ""]),
        PostVideoUploadOutcome.InProgress => language.postVideo_youtubeInProgress,
        PostVideoUploadOutcome.NotConfigured => language.postVideo_youtubeNotConfigured,
        PostVideoUploadOutcome.FilesMissing => language.postVideo_youtubeFilesMissing,
        _ => language.postVideo_youtubeFailed.Fill([(result.Error ?? "").EncodeHtml()])
    };
}
