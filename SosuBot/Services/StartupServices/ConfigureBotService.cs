using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using SosuBot.Configuration;
using SosuBot.TelegramHandlers;
using SosuBot.TelegramHandlers.Abstract;
using SosuBot.TelegramHandlers.Callbacks;
using SosuBot.TelegramHandlers.Commands;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace SosuBot.Services.StartupServices;

public class ConfigureBotService(IServiceProvider serviceProvider) : IHostedService
{
    private readonly ITelegramBotClient _botClient = serviceProvider.GetRequiredService<ITelegramBotClient>();
    private readonly ILogger<ConfigureBotService> _logger = serviceProvider.GetRequiredService<ILogger<ConfigureBotService>>();
    private readonly BotConfiguration _botConfig = serviceProvider.GetRequiredService<IOptions<BotConfiguration>>().Value;
    private readonly BeatmapFileCache _beatmapFileCache = serviceProvider.GetRequiredService<BeatmapFileCache>();

    private static readonly BotCommand[] BotCommands = [
        CreateBotCommand(OsuSetCommand.Commands[0], OsuSetCommand.Description),
        CreateBotCommand(OsuModeCommand.Commands[0], OsuModeCommand.Description),
        CreateBotCommand(OsuUserCommand.Commands[0], OsuUserCommand.Description),
        CreateBotCommand(OsuUserIdCommand.Commands[0], OsuUserIdCommand.Description),
        CreateBotCommand(OsuLastWithCoverCommand.Commands[0], OsuLastWithCoverCommand.Description),
        CreateBotCommand(OsuLastPassedCommand.Commands[0], OsuLastPassedCommand.Description),
        CreateBotCommand(OsuScoreCommand.Commands[0], OsuScoreCommand.Description),
        CreateBotCommand(OsuUserbestCommand.Commands[0], OsuUserbestCommand.Description),
        CreateBotCommand(OsuCompareCommand.Commands[0], OsuCompareCommand.Description),
        CreateBotCommand(OsuChatstatsCommand.Commands[0], OsuChatstatsCommand.Description),
        CreateBotCommand(OsuChatstatsExcludeCommand.Commands[0], OsuChatstatsExcludeCommand.Description),
        CreateBotCommand(OsuChatstatsIncludeCommand.Commands[0], OsuChatstatsIncludeCommand.Description),
        CreateBotCommand(TopicBotCommand.Commands[0], TopicBotCommand.Description),
        CreateBotCommand(OsuLastBestCommand.Commands[0], OsuLastBestCommand.Description),
        CreateBotCommand(OsuUpdateCommand.Commands[0], OsuUpdateCommand.Description),
        CreateBotCommand(OsuChatBeatmapLeaderboardCommand.Commands[0], OsuChatBeatmapLeaderboardCommand.Description),
        CreateBotCommand(OsuCardCommand.Commands[0], OsuCardCommand.Description),
        CreateBotCommand(RandomBeatmapCommand.Commands[0], RandomBeatmapCommand.Description),
        CreateBotCommand(OsuCalcCommand.Commands[0], OsuCalcCommand.Description),
        CreateBotCommand(TrackCommand.Commands[0], TrackCommand.Description),
        CreateBotCommand(ReplayRenderCommand.Commands[0], ReplayRenderCommand.Description),
        CreateBotCommand(RenderSettingsCommand.Commands[0], RenderSettingsCommand.Description),
        CreateBotCommand(RenderSkinSetCommand.Commands[0], RenderSkinSetCommand.Description),
        CreateBotCommand(RenderCursorSizeCommand.Commands[0], RenderCursorSizeCommand.Description),
        CreateBotCommand(RenderScrollSpeedCommand.Commands[0], RenderScrollSpeedCommand.Description),
        CreateBotCommand(GetRankingCommand.Commands[0], GetRankingCommand.Description),
        CreateBotCommand(GetDailyStatisticsCommand.Commands[0], GetDailyStatisticsCommand.Description),
        CreateBotCommand(GetWeeklyStatisticsCommand.Commands[0], GetWeeklyStatisticsCommand.Description),
        CreateBotCommand(GetMonthlyStatisticsCommand.Commands[0], GetMonthlyStatisticsCommand.Description),
        CreateBotCommand(HelpCommand.Commands[0], HelpCommand.Description),
        CreateBotCommand(SetLanguageCommand.Commands[0], SetLanguageCommand.Description),
        CreateBotCommand(StartCommand.Commands[0], StartCommand.Description),
    ];

    private static BotCommand CreateBotCommand(string command, string description) =>
        new(command.TrimStart('/'), description);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _beatmapFileCache.WarmUpAsync().WaitAsync(cancellationToken);

        //await _botClient.LogOut();
        //_logger.LogInformation("Successfully logged out");

        // Configure bot
        User botUser = await _botClient.GetMe();
        _botConfig.Username = botUser.Username!;
        _botConfig.Id = botUser.Id;

        // Configure bot commands
        await _botClient.SetMyCommands(BotCommands, cancellationToken: cancellationToken);
        _logger.LogInformation("Successfully set bot commands");

        // Register command handlers
        RegisterCommand<StartCommand>(StartCommand.Commands);
        RegisterCommand<HelpCommand>(HelpCommand.Commands);
        RegisterCommand<SetLanguageCommand>(SetLanguageCommand.Commands);
        RegisterCommand<OsuSetCommand>(OsuSetCommand.Commands);
        RegisterCommand<OsuModeCommand>(OsuModeCommand.Commands);
        RegisterCommand<OsuUserbestCommand>(OsuUserbestCommand.Commands);
        RegisterCommand<OsuChatstatsCommand>(OsuChatstatsCommand.Commands);
        RegisterCommand<OsuChatstatsExcludeCommand>(OsuChatstatsExcludeCommand.Commands);
        RegisterCommand<OsuChatstatsIncludeCommand>(OsuChatstatsIncludeCommand.Commands);
        RegisterCommand<TopicBotCommand>(TopicBotCommand.Commands);
        RegisterCommand<OsuCompareCommand>(OsuCompareCommand.Commands);
        RegisterCommand<OsuLastCommand>(OsuLastCommand.Commands);
        RegisterCommand<OsuLastBestCommand>(OsuLastBestCommand.Commands);
        RegisterCommand<OsuLastWithCoverCommand>(OsuLastWithCoverCommand.Commands);
        RegisterCommand<OsuLastPassedCommand>(OsuLastPassedCommand.Commands);
        RegisterCommand<OsuLastRichCommand>(OsuLastRichCommand.Commands);
        RegisterCommand<OsuUserCommand>(OsuUserCommand.Commands);
        RegisterCommand<OsuUserIdCommand>(OsuUserIdCommand.Commands);
        RegisterCommand<OsuUserWidgetCommand>(OsuUserWidgetCommand.Commands);
        RegisterCommand<OsuUserPictureCommand>(OsuUserPictureCommand.Commands);
        RegisterCommand<OsuScoreCommand>(OsuScoreCommand.Commands);
        RegisterCommand<OsuScorePictureCommand>(OsuScorePictureCommand.Commands);
        // In a chat that chose pictures in /start, /user and /score answer like /userp and /scorep, /last with a score card
        // or a picture of the list, /userbest and /lastbest with a picture of the list.
        RegisterPictureVariant<OsuUserPictureCommand>(OsuUserCommand.Commands);
        RegisterPictureVariant<OsuScorePictureCommand>(OsuScoreCommand.Commands);
        RegisterPictureVariant<OsuUserbestPictureCommand>(OsuUserbestCommand.Commands);
        RegisterPictureVariant<OsuLastBestPictureCommand>(OsuLastBestCommand.Commands);
        RegisterPictureVariant<OsuLastPictureCommand>(OsuLastWithCoverCommand.Commands);
        RegisterPictureVariant<OsuLastPictureCommand>(OsuLastCommand.Commands);
        RegisterPictureVariant<OsuLastPassedPictureCommand>(OsuLastPassedCommand.Commands);
        RegisterCommand<MsgCommand>(MsgCommand.Commands);
        RegisterCommand<DbCommand>(DbCommand.Commands);
        RegisterCommand<CustomCommand>(CustomCommand.Commands);
        // In development: answers admins only and is kept out of /help and the command menu for now.
        RegisterCommand<AiCommand>(AiCommand.Commands);
        RegisterCommand<DeleteCommand>(DeleteCommand.Commands);
        RegisterCommand<GetDailyStatisticsCommand>(GetDailyStatisticsCommand.Commands);
        RegisterCommand<GetWeeklyStatisticsCommand>(GetWeeklyStatisticsCommand.Commands);
        RegisterCommand<GetMonthlyStatisticsCommand>(GetMonthlyStatisticsCommand.Commands);
        RegisterCommand<GetRankingCommand>(GetRankingCommand.Commands);
        RegisterCommand<ReplayRenderCommand>(ReplayRenderCommand.Commands);
        RegisterCommand<RenderSkinSetCommand>(RenderSkinSetCommand.Commands);
        RegisterCommand<RenderCursorSizeCommand>(RenderCursorSizeCommand.Commands);
        RegisterCommand<RenderScrollSpeedCommand>(RenderScrollSpeedCommand.Commands);
        RegisterCommand<RenderSettingsCommand>(RenderSettingsCommand.Commands);
        RegisterCommand<TrackCommand>(TrackCommand.Commands);
        RegisterCommand<OsuChatBeatmapLeaderboardCommand>(OsuChatBeatmapLeaderboardCommand.Commands);
        RegisterCommand<OsuCalcCommand>(OsuCalcCommand.Commands);
        RegisterCommand<OsuUpdateCommand>(OsuUpdateCommand.Commands);
        RegisterCommand<RandomBeatmapCommand>(RandomBeatmapCommand.Commands);
        RegisterCommand<OsuCardCommand>(OsuCardCommand.Commands);
        RegisterCommand<VideoPreviewCommand>(VideoPreviewCommand.Commands);
        RegisterCommand<PostVideoCommand>(PostVideoCommand.Commands);

        // Register callbacks
        RegisterCallback<OsuUserCallback>(OsuUserCallback.Command);
        RegisterCallback<OsuUserPictureCallback>(OsuUserPictureCallback.Command);
        RegisterCallback<OsuUserBestCallback>(OsuUserBestCallback.Command);
        RegisterCallback<PostVideoUploadCallback>(PostVideoUploadCallback.Command);
        RegisterCallback<OsuSongPreviewCallback>(OsuSongPreviewCallback.Command);
        RegisterCallback<RenderStatusCallback>(RenderStatusCallback.Command);
        RegisterCallback<RenderCancelCallback>(RenderCancelCallback.Command);
        RegisterCallback<RenderSettingsCallback>(RenderSettingsCallback.Command);
        RegisterCallback<SetLanguageCallback>(SetLanguageCallback.Command);
        RegisterCallback<StartCallback>(StartCallback.Command);
        RegisterCallback<HelpCallback>(HelpCallback.Command);
        RegisterCallback<OsuScoreCallback>(OsuScoreCallback.Command);
    }

    void RegisterCommand<T>(IEnumerable<string> commands) where T : CommandBase<Message>
    {
        string[] commandNames = commands.ToArray();
        string metricName = commandNames.First();
        foreach (var cmd in commandNames)
        {
            UpdateHandler.Commands[cmd] = provider => ActivatorUtilities.CreateInstance<T>(provider);
            UpdateHandler.CommandMetricNames[cmd] = metricName;
        }
    }
    void RegisterPictureVariant<T>(IEnumerable<string> textCommands) where T : CommandBase<Message>
    {
        foreach (string cmd in textCommands)
            UpdateHandler.PictureCommands[cmd] = provider => ActivatorUtilities.CreateInstance<T>(provider);
    }

    void RegisterCallback<T>(string callbackData) where T : CommandBase<CallbackQuery>
    {
        UpdateHandler.Callbacks[callbackData] = provider => ActivatorUtilities.CreateInstance<T>(provider);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _beatmapFileCache.FlushIndexAsync(cancellationToken);
        _logger.LogInformation("Bot is stopping...");
    }
}
