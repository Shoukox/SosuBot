using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SosuBot.Configuration;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Monitoring;
using SosuBot.Players;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.Services.Ai;
using SosuBot.TelegramHandlers.Abstract;
using SosuBot.TelegramHandlers.Commands;
using SosuBot.TelegramHandlers.Text;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using DummyCallback = SosuBot.TelegramHandlers.Callbacks.DummyCallback;

// ReSharper disable ConvertTypeCheckPatternToNullCheck

namespace SosuBot.TelegramHandlers;

public class UpdateHandler(
    BotContext database,
    IOptions<BotConfiguration> botConfig,
    ILogger<UpdateHandler> logger,
    BotMetrics metrics,
    CommandUsageRecorder commandUsageRecorder,
    IServiceProvider serviceProvider,
    TelegramUserDirectory userDirectory,
    AiChatMemory aiChatMemory,
    AiChatResponder aiChatResponder,
    ReplayCardService replayCardService,
    CommandPipeline commandPipeline,
    TimeProvider timeProvider) : IUpdateHandler
{
    /// <summary>Command factories; each takes the update's scoped provider, so commands get scoped services.</summary>
    public static Dictionary<string, Func<IServiceProvider, CommandBase<Message>>> Commands { get; set; } = new();
    public static Dictionary<string, string> CommandMetricNames { get; set; } = new();
    public static Dictionary<string, Func<IServiceProvider, CommandBase<CallbackQuery>>> Callbacks { get; set; } = new();

    /// <summary>
    /// Commands that answer with a picture instead in a chat whose <see cref="ReplyStyle" /> is pictures: /user like
    /// /userp, /score like /scorep.
    /// </summary>
    public static Dictionary<string, Func<IServiceProvider, CommandBase<Message>>> PictureCommands { get; set; } = new();

    /// <summary>The running command's reply, so that an error can replace its «подождите…».</summary>
    private ICommandReply? _commandReply;

    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source,
        CancellationToken cancellationToken)
    {
        logger.LogError(exception, "HandleError (source: {Source})", source);
        return Task.CompletedTask;
    }

    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested(); 
        metrics.RecordUpdateReceived(update);
        long startedAt = System.Diagnostics.Stopwatch.GetTimestamp();

        try
        {
            if (await IsBlockedTopicAsync(update, cancellationToken))
            {
                if (update.CallbackQuery is { } blockedCallback)
                    await blockedCallback.AnswerAsync(botClient);

                metrics.RecordUpdateProcessed(update, "ignored", System.Diagnostics.Stopwatch.GetElapsedTime(startedAt).TotalSeconds);
                return;
            }

            await (update switch
            {
                { Message: { } message } => OnMessage(botClient, message, cancellationToken),
                { ChatMember: { } chatMember } => OnChatMemberUpdated(chatMember, cancellationToken),
                { CallbackQuery: { } callbackQuery } => OnCallbackQuery(botClient, callbackQuery, cancellationToken),
                { StoppedMessageGeneration: { } stopped } => OnGenerationStopped(stopped),
                _ => DoNothing()
            });
            metrics.RecordUpdateProcessed(update, "success", System.Diagnostics.Stopwatch.GetElapsedTime(startedAt).TotalSeconds);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            metrics.RecordUpdateProcessed(update, "cancelled", System.Diagnostics.Stopwatch.GetElapsedTime(startedAt).TotalSeconds);
            throw;
        }
        catch (Telegram.Bot.Exceptions.ApiRequestException exception) when (exception.IsMessageNotModified())
        {
            metrics.RecordUpdateProcessed(update, "ignored", System.Diagnostics.Stopwatch.GetElapsedTime(startedAt).TotalSeconds);
            logger.LogDebug("Ignored an unchanged Telegram message response");
        }
        catch (Exception e)
        {
            metrics.RecordUpdateProcessed(update, "error", System.Diagnostics.Stopwatch.GetElapsedTime(startedAt).TotalSeconds);
            await HandleErrorForUpdateAsync(botClient, update, e, HandleErrorSource.HandleUpdateError, cancellationToken);
        }
    }

    private async Task<bool> IsBlockedTopicAsync(Update update, CancellationToken cancellationToken)
    {
        Message? message = update.Message ?? update.CallbackQuery?.Message;
        if (message?.MessageThreadId is not { } topicId)
            return false;

        string? text = message.Text ?? message.Caption;
        if (text is not null &&
            text.IsCommand() &&
            text.GetCommand().RemoveUsernamePostfix(botConfig.Value.Username)
                .Equals(TopicBotCommand.Commands[0], StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        TelegramChat? chat = await database.TelegramChats
            .FirstOrDefaultAsync(chat => chat.ChatId == message.Chat.Id, cancellationToken);
        return chat?.BlockedTopicIds?.Contains(topicId) == true;
    }

    private async Task HandleErrorForUpdateAsync(ITelegramBotClient botClient, Update update, Exception exception,
        HandleErrorSource source, CancellationToken cancellationToken)
    {
        // Telegram Bot API error 400: Bad Request: message is not modified: specified new message content and reply markup are exactly the same as a current content and reply markup of the message
        if (exception is Telegram.Bot.Exceptions.ApiRequestException apiEx && apiEx.IsMessageNotModified())
        {
            logger.LogDebug("Ignored an unchanged Telegram message response (source: {Source})", source);
            return;
        }

        logger.LogError(exception, "Failed to handle Telegram update (source: {Source})", source);

        if (OsuApiAvailabilityHelper.IsUnavailable(exception))
        {
            ILocalization language = database.GetLocalization(
                update.Message?.Chat.Id ?? update.CallbackQuery?.Message?.Chat.Id);
            if (update.Message is { } osuMessage)
            {
                await ReplyWithErrorAsync(botClient, osuMessage, language.error_osuServerUnavailable);
            }
            else if (update.CallbackQuery is { } osuCallback)
            {
                await osuCallback.AnswerAsync(
                    botClient,
                    language.error_osuServerUnavailable,
                    showAlert: true);
            }

            return;
        }

        // if a text-command message
        if (update.Message is { Text: string } msg && msg.Text.IsCommand())
        {
            OsuUser? admin = await database.OsuUsers.FirstOrDefaultAsync(u => u.IsAdmin, cancellationToken);
            if (admin is null) return;

            var errorText =
                $"Произошла ошибка.\n" +
                $"Пожалуйста, сообщите о ней {TelegramHelper.GetUserUrlWrappedInString(admin.TelegramId, "создателю")} (@Shoukkoo)";
            await ReplyWithErrorAsync(botClient, msg, errorText);
        }
        // if a callback query
        else if (update.CallbackQuery is { Data: string } callbackQuery)
        {
            await callbackQuery.AnswerAsync(botClient);
        }
    }

    /// <summary>An error replaces the command's «подождите…», or else answers the command.</summary>
    private Task ReplyWithErrorAsync(ITelegramBotClient botClient, Message message, string text) =>
        _commandReply is { IsWaiting: true } waiting
            ? waiting.SendAsync(text)
            : message.ReplyAsync(botClient, text);

    private async Task OnMessage(ITelegramBotClient botClient, Message msg, CancellationToken cancellationToken)
    {
        userDirectory.Remember(msg.From);
        userDirectory.Remember(msg.ReplyToMessage?.From);
        foreach (User newMember in msg.NewChatMembers ?? [])
            userDirectory.Remember(newMember);
        foreach ((User mentioned, _) in TelegramPlayerRequests.TextMentions(msg))
            userDirectory.Remember(mentioned);
        // Every message, so the AI knows what the chat was talking about when somebody calls her.
        aiChatMemory.Remember(msg);

        // Add new chat and update chat members
        await database.AddOrUpdateTelegramChat(msg, logger, cancellationToken);

        // A replay file gets a card with the play; with /render in its caption the command takes it instead.
        if (msg.From is not null && ReplayCardService.IsReplayFile(msg.Document) && msg.Caption?.IsCommand() != true)
            await replayCardService.SendAsync(botClient, msg, database.GetLocalization(msg.Chat.Id), cancellationToken);

        if (msg.Text == null)
        {
            if (msg.Caption != null)
            {
                msg.Text = msg.Caption;
                msg.Entities = msg.CaptionEntities;
            }
            else
            {
                return;
            }
        }
        if (msg.From is null) return;

        // msg.Text is guaranteed to be not null
        // Execute necessary functions
        if (msg.Text.IsCommand())
            await OnCommand(botClient, msg, cancellationToken);
        else
            await OnText(botClient, msg, cancellationToken);
    }

    private Task OnChatMemberUpdated(ChatMemberUpdated chatMember, CancellationToken cancellationToken)
    {
        userDirectory.Remember(chatMember.NewChatMember.User);
        return database.AddOrUpdateTelegramChat(chatMember, logger, cancellationToken);
    }

    private async Task OnCallbackQuery(ITelegramBotClient botClient, CallbackQuery callbackQuery,
        CancellationToken cancellationToken)
    {
        if (callbackQuery.Data is not { } data) return;

        var command = data.Split(" ")[0];
        Func<IServiceProvider, CommandBase<CallbackQuery>> callbackFactory =
            Callbacks.GetValueOrDefault(command, _ => new DummyCallback());
        CommandBase<CallbackQuery> executableCommand = callbackFactory(serviceProvider);

        Func<ILocalization> language = () => database.GetLocalization(callbackQuery.Message?.Chat.Id);
        var reply = TelegramCommandReply.ToButton(botClient, callbackQuery, language, timeProvider, cancellationToken);
        try
        {
            await commandPipeline.RunAsync(executableCommand,
                new CommandContext<CallbackQuery>(botClient, callbackQuery, reply, language, cancellationToken));
        }
        catch (Telegram.Bot.Exceptions.ApiRequestException exception) when (exception.IsMessageNotModified())
        {
            // A second click on a button whose answer is already shown: only the spinner on the button is left.
            await reply.AnswerAsync();
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    private async Task OnCommand(ITelegramBotClient botClient, Message msg, CancellationToken cancellationToken)
    {
        var command = msg.Text!.GetCommand().RemoveUsernamePostfix(botConfig.Value.Username);
        bool isKnownCommand = Commands.TryGetValue(command, out Func<IServiceProvider, CommandBase<Message>>? commandFactory);
        commandFactory ??= _ => new DummyCommand();
        if (PictureCommands.TryGetValue(command, out Func<IServiceProvider, CommandBase<Message>>? pictureFactory) &&
            await database.WantsPicturesAsync(msg.Chat.Id, cancellationToken))
            commandFactory = pictureFactory;
        CommandBase<Message> executableCommand = commandFactory(serviceProvider);
        string recordedCommand = isKnownCommand
            ? CommandMetricNames.GetValueOrDefault(command, command)
            : "unknown";
        long startedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        string status = "success";

        try
        {
            await commandPipeline.RunAsync(executableCommand, CreateContext(botClient, msg, cancellationToken));
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            status = "cancelled";
            throw;
        }
        catch (Telegram.Bot.Exceptions.ApiRequestException exception) when (exception.IsMessageNotModified())
        {
            status = "success";
            throw;
        }
        catch
        {
            status = "error";
            throw;
        }
        finally
        {
            await commandUsageRecorder.RecordAsync(
                recordedCommand,
                status,
                System.Diagnostics.Stopwatch.GetElapsedTime(startedAt),
                cancellationToken);
        }
    }

    private async Task OnText(ITelegramBotClient botClient, Message msg, CancellationToken cancellationToken)
    {
        CommandBase<Message> textHandler = ActivatorUtilities.CreateInstance<TextHandler>(serviceProvider);
        await commandPipeline.RunAsync(textHandler, CreateContext(botClient, msg, cancellationToken));
        await database.SaveChangesAsync(cancellationToken);
    }

    private CommandContext<Message> CreateContext(ITelegramBotClient botClient, Message msg,
        CancellationToken cancellationToken)
    {
        Func<ILocalization> language = () => database.GetLocalization(msg.Chat.Id);
        var reply = TelegramCommandReply.ToCommand(botClient, msg, language, timeProvider, cancellationToken);
        _commandReply = reply;
        return new CommandContext<Message>(botClient, msg, reply, language, cancellationToken);
    }

    /// <summary>The stop button under a streamed AI draft.</summary>
    private Task OnGenerationStopped(MessageGenerationStopped stopped)
    {
        aiChatResponder.Stop(stopped.Chat.Id, stopped.DraftId);
        return Task.CompletedTask;
    }

    private Task DoNothing()
    {
        return Task.CompletedTask;
    }

}
