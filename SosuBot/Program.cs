using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SosuBot.YouTube;
using Npgsql;
using OsuApi.BanchoV2;
using Polly;
using SosuBot.Beatmaps;
using SosuBot.Configuration;
using SosuBot.Calculators;
using SosuBot.Players;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Graphics;
using SosuBot.Helpers;
using SosuBot.Shared.Logging;
using SosuBot.Shared.Monitoring;
using SosuBot.Shared.Http;
using SosuBot.Monitoring;
using SosuBot.PerformanceCalculator;
using SosuBot.Services;
using SosuBot.Services.Ai;
using SosuBot.Services.BackgroundServices;
using SosuBot.Services.StartupServices;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers;
using SosuBot.TelegramHandlers.Abstract;
using StackExchange.Redis;
using Telegram.Bot;

namespace SosuBot;

internal class Program
{
    private static void Main(string[] args)
    {
        Run(args);
    }

    private static void Run(string[] args)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

        // Configuration
        var configurationFileName = "appsettings.json";
        bool requestedMigrateOnly = builder.Configuration.GetValue("Database:MigrateOnly", false);
        if (!requestedMigrateOnly && !File.Exists(configurationFileName))
            throw new FileNotFoundException($"{configurationFileName} was not found!", configurationFileName);

        // Logging
        var loggingFileName = "logs/{Date}.log";
        builder.Logging.AddFile(loggingFileName, LogLevel.Warning);
        builder.Logging.AddConsoleFormatter<CustomConsoleFormatter, CustomConsoleFormatterOptions>();

        string? sentryDsn = builder.Configuration["Sentry:Dsn"];
        if (!string.IsNullOrWhiteSpace(sentryDsn))
        {
            builder.Logging.AddSentry(options =>
            {
                options.Dsn = sentryDsn;
                options.Environment = builder.Configuration["Sentry:Environment"] ?? builder.Environment.EnvironmentName;
                options.Release = builder.Configuration["Sentry:Release"];
                options.MinimumBreadcrumbLevel = LogLevel.Error;
                options.MinimumEventLevel = LogLevel.Error;
                options.SendDefaultPii = false;
                options.IsEnvironmentUser = false;
                options.AttachStacktrace = true;
                options.EnableLogs = builder.Configuration.GetValue("Sentry:EnableLogs", false);
                options.TracesSampleRate = builder.Configuration.GetValue("Sentry:TracesSampleRate", 0.1);
                options.CaptureFailedRequests = false;
                options.TracePropagationTargets.Clear();
                options.MaxBreadcrumbs = 50;
                options.SetBeforeSend(sentryEvent =>
                    sentryEvent.Exception is OperationCanceledException ? null : sentryEvent);
                options.ConfigureScope(scope =>
                {
                    scope.SetTag("service", "sosubot");
                    scope.SetTag("runtime", ".NET 10 Generic Host");
                });
            });
        }

        // Policy
        Func<ILogger, IAsyncPolicy<HttpResponseMessage>> pollyPolicies = PollyPolicies.GetCombinedPolicy;
        Func<ILogger, IAsyncPolicy<HttpResponseMessage>> telegramPollyPolicy = PollyPolicies.GetTelegramPolicy;

        // Services
        IConfigurationSection botConfig = builder.Configuration.GetSection(nameof(BotConfiguration));
        IConfigurationSection renderConfig = builder.Configuration.GetSection(nameof(RenderConfiguration));
        builder.Services.Configure<BotConfiguration>(botConfig);
        builder.Services.Configure<BeatmapsConfiguration>(builder.Configuration.GetSection(nameof(BeatmapsConfiguration)));
        builder.Services.Configure<OsuApiV2Configuration>(builder.Configuration.GetSection(nameof(OsuApiV2Configuration)));
        builder.Services.Configure<OpenAiConfiguration>(builder.Configuration.GetSection(nameof(OpenAiConfiguration)));
        builder.Services.Configure<RenderConfiguration>(renderConfig);
        builder.Services.Configure<MonitoringConfiguration>(builder.Configuration.GetSection("Monitoring"));
        builder.Services.Configure<YouTubeConfiguration>(builder.Configuration.GetSection(nameof(YouTubeConfiguration)));
        builder.Services.AddSingleton(services => services.GetRequiredService<IOptions<YouTubeConfiguration>>().Value);
        // One upload of a 1440p video takes minutes; the connections are renewed for Google's DNS.
        builder.Services.AddSingleton(services => new YouTubeUploader(
            new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
                { Timeout = TimeSpan.FromHours(3) },
            services.GetRequiredService<YouTubeConfiguration>()));
        builder.Services.AddSingleton<BotMetrics>();
        // Disposed with the host; the calculator owns a bounded in-memory cache.
        builder.Services.AddSingleton<IPerformanceCalculator>(_ => new PPCalculator());
        // Long beatmaps (docs/adr/0001-long-beatmaps-use-rosu-pp.md).
        builder.Services.AddSingleton(provider =>
            new RosuPerformanceCalculator(provider.GetRequiredService<ILogger<RosuPerformanceCalculator>>()));
        builder.Services.AddSingleton<IBeatmapFileSource>(provider => provider.GetRequiredService<BeatmapsService>());
        builder.Services.AddSingleton<PlayEvaluator>();
        builder.Services.AddSingleton<CommandUsageRecorder>();
        builder.Services.AddHostedService<MetricsServerHostedService>();
        builder.Services.AddHostedService<MetricsSnapshotBackgroundService>();
        builder.Services.AddSingleton<TelegramUserDirectory>();
        builder.Services.AddSingleton<IOsuPlayerDirectory, BanchoOsuPlayerDirectory>();
        builder.Services.AddScoped<ILinkedPlayers, DatabaseLinkedPlayers>();
        builder.Services.AddScoped<PlayerLookup>();
        builder.Services.AddSingleton<IOsuBeatmaps, CachedOsuBeatmaps>();
        builder.Services.AddScoped<IChatBeatmaps, DatabaseChatBeatmaps>();
        builder.Services.AddScoped<BeatmapLookup>();
        builder.Services.AddSingleton<ChatModerationService>();
        builder.Services.AddCustomHttpClient(
                            nameof(ITelegramBotClient),
                            32_767,
                            timeout: TimeSpan.FromSeconds(45),
                            retryPolicy: telegramPollyPolicy,
                            connectTimeout: TimeSpan.FromSeconds(8))
                        .AddTypedClient<ITelegramBotClient>((httpClient, sp) =>
                        {
                            IOptions<BotConfiguration> options = sp.GetRequiredService<IOptions<BotConfiguration>>();
                            var telegramOptions = new TelegramBotClientOptions(options.Value.Token, baseUrl: botConfig[nameof(BotConfiguration.ApiServerUrl)]);
                            return new TelegramBotClient(telegramOptions, httpClient);
                        });
        builder.Services.AddCustomHttpClient("CustomHttpClient", 300, retryPolicy: pollyPolicies);
        builder.Services.AddCustomHttpClient(
                        "OsuApiHttpClient",
                        300,
                        executionsPerSecond: 7,
                        retryPolicy: pollyPolicies)
                        .AddHttpMessageHandler(() => new OsuApiAvailabilityHandler());
        builder.Services.AddCustomHttpClient(BeatmapsService.HttpClientName, 300, retryPolicy: pollyPolicies);
        builder.Services.AddCustomHttpClient(nameof(ReplayRenderService), 32_767, TimeSpan.FromMinutes(10));

        builder.Services.AddSingleton(provider =>
        {
            OsuApiV2Configuration config = builder.Configuration.GetSection(nameof(OsuApiV2Configuration)).Get<OsuApiV2Configuration>()!;
            HttpClient httpClient = provider.GetRequiredService<IHttpClientFactory>().CreateClient("OsuApiHttpClient");
            ILogger<BanchoApiV2> logger = provider.GetRequiredService<ILogger<BanchoApiV2>>();
            return new BanchoApiV2(config.ClientId, config.ClientSecret, httpClient);
        });

        builder.Services.AddSingleton<CachingHelper>();
        builder.Services.AddSingleton<ScoreHelper>();
        builder.Services.AddSingleton<PlayerSkillCalculator>();
        builder.Services.AddSingleton<ProfileCardGenerator>();
        builder.Services.AddSingleton<ScorePreviewGenerator>();
        builder.Services.AddSingleton<ReplayCardGenerator>();
        builder.Services.AddSingleton<ReplayCardService>();
        builder.Services.AddSingleton<UserProfileCardGenerator>();
        builder.Services.AddSingleton<UserProfileCardService>();
        builder.Services.AddSingleton<ScoreCardGenerator>();
        builder.Services.AddSingleton<ScoreCardService>();
        builder.Services.AddSingleton<ScoreListCardGenerator>();
        builder.Services.AddSingleton<ScoreListCardService>();
        builder.Services.AddSingleton<BeatmapCardGenerator>();
        builder.Services.AddSingleton<BeatmapCardService>();
        builder.Services.AddSingleton<ReplyStyleExamplesGenerator>();
        builder.Services.AddSingleton<ReplyStyleExamples>();
        builder.Services.AddSingleton<OsuProfileImageService>();
        builder.Services.AddSingleton<OsuCardService>();
        builder.Services.AddSingleton<VideoPreviewService>();
        builder.Services.AddSingleton<PostVideoArtifactService>();
        builder.Services.AddSingleton<PostVideoUploadService>();
        builder.Services.AddSingleton<ReplayRenderPreparationService>();
        builder.Services.AddSingleton<ReplayRenderWorkflowService>();
        builder.Services.AddSingleton<ReplayRenderPresentationService>();
        builder.Services.AddSingleton<UpdateQueueService>();
        builder.Services.AddSingleton(serviceProvider =>
        {
            ILogger<ReplayRenderService> logger = serviceProvider.GetRequiredService<ILogger<ReplayRenderService>>();
            HttpClient httpClient = serviceProvider.GetRequiredService<IHttpClientFactory>()
                .CreateClient(nameof(ReplayRenderService));
            return new ReplayRenderService(
                new(renderConfig[nameof(RenderConfiguration.RenderUrl)]!),
                int.Parse(renderConfig[nameof(RenderConfiguration.ClientId)]!),
                renderConfig[nameof(RenderConfiguration.ClientSecret)]!,
                logger,
                httpClient);
        });
        builder.Services.AddSingleton<IAiModel, OpenAiModel>();
        builder.Services.AddSingleton(_ => AiPersona.FromFile());
        builder.Services.AddSingleton<AiReplyGenerator>();
        builder.Services.AddAiTools();
        builder.Services.AddSingleton<SosuBot.Services.Ai.AiChatMemory>();
        builder.Services.AddSingleton<SosuBot.Services.Ai.AiChatResponder>();
        builder.Services.AddSingleton<BeatmapFileCache>();
        builder.Services.AddSingleton<BeatmapsService>();

        // Redis
        var redisHost = builder.Configuration["Redis:Host"]!;
        if(!int.TryParse(builder.Configuration["Redis:Port"], out int redisPort))
        {
            redisPort = 6379;
            Log("Failed to parse Redis port from configuration, defaulting to 6379");
        }

        var redisConfigurationOptions = new ConfigurationOptions()
        {
            EndPoints =
                {
                    { redisHost, redisPort }
                },
            KeepAlive = 10,
            AbortOnConnectFail = false,
            ConnectTimeout = 2000
        };
        builder.Services.AddStackExchangeRedisCache(options =>
        {
            options.ConfigurationOptions = redisConfigurationOptions;
            options.InstanceName = $"SosuBot{Environment.TickCount}:";
        });
        builder.Services.AddHybridCache(options =>
        {
            // Images of beatmaps and players are cached too (CachingHelper); the default limit is 1 MB.
            options.MaximumPayloadBytes = CachingHelper.MaximumImageBytes;
            options.DefaultEntryOptions = new HybridCacheEntryOptions()
            {
                Flags = HybridCacheEntryFlags.DisableLocalCache
            };
        });

        // Redis RateLimiter
        builder.Services.AddSingleton(provide =>
        {
            var redis = ConnectionMultiplexer.Connect(redisConfigurationOptions);
            ILogger<TokenBucketRateLimiter> logger = provide.GetRequiredService<ILogger<TokenBucketRateLimiter>>();
            return new RateLimiterFactory(redis, logger);
        });

        builder.Services.AddSingleton<ICommandRateLimits, RedisCommandRateLimits>();
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<CommandPipeline>();
        builder.Services.AddScoped<UpdateHandler>();
        builder.Services.AddHostedService<ConfigureBotService>();
        builder.Services.AddHostedService<PollingBackgroundService>();
        builder.Services.AddHostedService<UpdateHandlerBackgroundService>();
        builder.Services.AddHostedService<TrackedScoreNotificationBackgroundService>();
        builder.Services.AddHostedService<DailyStatisticsReportDeliveryBackgroundService>();

        // Database
        string configuredConnectionString = builder.Configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");
        var connectionStringBuilder = new NpgsqlConnectionStringBuilder(configuredConnectionString);
        string? databasePasswordFile = builder.Configuration["Database:PasswordFile"];
        if (!string.IsNullOrWhiteSpace(databasePasswordFile))
        {
            if (!File.Exists(databasePasswordFile))
                throw new FileNotFoundException("PostgreSQL password file was not found.", databasePasswordFile);

            connectionStringBuilder.Password = File.ReadAllText(databasePasswordFile).Trim();
        }

        string connectionString = connectionStringBuilder.ConnectionString;
        Log($"Using PostgreSQL at {connectionStringBuilder.Host}:{connectionStringBuilder.Port}/" +
            $"{connectionStringBuilder.Database} as {connectionStringBuilder.Username}");
        builder.Services.AddDbContextPool<BotContext>(options =>
            options.UseLazyLoadingProxies()
                .UseNpgsql(connectionString, (m) => m.MapEnum<Playmode>())
                .ConfigureWarnings(m => m.Ignore(RelationalEventId.PendingModelChangesWarning)));

        IHost app = builder.Build();
        bool migrateOnly = requestedMigrateOnly;
        bool migrateOnStartup = builder.Configuration.GetValue("Database:MigrateOnStartup", true);
        if (migrateOnly || migrateOnStartup)
        {
            using IServiceScope scope = app.Services.CreateScope();
            BotContext database = scope.ServiceProvider.GetRequiredService<BotContext>();
            database.Database.Migrate();
        }

        if (migrateOnly)
        {
            Log("Database migrations completed; exiting migration-only mode");
            return;
        }

        app.Run();
    }

    private static void Log(string message)
    {
        Console.WriteLine($"\x1b[32m[{DateTime.Now:yyyy-MM-dd HH:mm:ss.ffff}][Program] \x1b[37m{message}\x1b[0m");
    }
}
