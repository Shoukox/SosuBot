using Markdig.Renderers.Html;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class MsgCommand(BotContext database, ILogger<MsgCommand> logger) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/msg"];
    public static readonly string Description = "отправить сообщение пользователю";
    private readonly BotContext _database = database;
    private readonly ILogger<MsgCommand> _logger = logger;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        OsuUser? osuUserInDatabase = await _database.OsuUsers.FindAsync(Context.Update.From!.Id);
        if (osuUserInDatabase is null || !osuUserInDatabase.IsAdmin) return;

        var parameters = Context.Update.Text!.GetCommandParameters()!;
        if (parameters[0] == "chats")
        {
            var msg = string.Join(" ", parameters[1..]);

            foreach (TelegramChat? chat in _database.TelegramChats.ToList())
                try
                {
                    await Task.Delay(500);
                    await Context.BotClient.SendMessage(chat.ChatId, msg);
                }
                catch (ApiRequestException reqEx)
                {
                    _logger.LogError(reqEx, "Telegram rejected a broadcast message in MsgCommand");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to send a broadcast message in MsgCommand");
                }
        }
        else if (parameters[0] == "all_except_uzosu_check")
        {
            string msg = string.Join(" ", parameters[1..]);
            OsuUser adminUser = _database.OsuUsers.First(m => m.IsAdmin); // Shoukko
            TelegramChat exceptChat = _database.TelegramChats.First(m => m.ChatId == -1002693455476); // uzosu

            List<TelegramChat> allChats = _database.TelegramChats.ToList();
            List<TelegramChat> filteredChats = allChats.Where(chat =>
            {
                // Skip the exceptChat
                if (chat.ChatId == exceptChat.ChatId) return false;

                // Skip if the chat is a user in the exceptChat
                if (exceptChat.ChatMembers?.Contains(chat.ChatId) == true) return false;

                // Skip if the chat contains me
                if (chat.ChatMembers?.Contains(adminUser.TelegramId) == true) return false;

                return true;
            }).ToList();

            await Context.BotClient.SendMessage(adminUser.TelegramId, msg, ParseMode.Html);
            await Context.BotClient.SendMessage(adminUser.TelegramId, $"Отправка будет в {filteredChats.Count}/{allChats.Count} чатов. Конец.", ParseMode.Html);
        }
        else if (parameters[0] == "all_except_uzosu")
        {
            string msg = string.Join(" ", parameters[1..]);
            OsuUser adminUser = _database.OsuUsers.First(m => m.IsAdmin); // Shoukko
            TelegramChat exceptChat = _database.TelegramChats.First(m => m.ChatId == -1002693455476); // uzosu

            List<TelegramChat> allChats = _database.TelegramChats.ToList();
            List<TelegramChat> filteredChats = allChats.Where(chat =>
            {
                // Skip the exceptChat
                if (chat.ChatId == exceptChat.ChatId) return false;

                // Skip if the chat is a user in the exceptChat
                if (exceptChat.ChatMembers?.Contains(chat.ChatId) == true) return false;

                // Skip if the chat contains me
                if (chat.ChatMembers?.Contains(adminUser.TelegramId) == true) return false;

                return true;
            }).ToList();

            await Context.BotClient.SendMessage(adminUser.TelegramId, msg, ParseMode.Html);
            await Context.BotClient.SendMessage(adminUser.TelegramId, $"Начинаем отправку в {filteredChats.Count}/{allChats.Count} чатов", ParseMode.Html);

            int sent = 0;
            foreach (TelegramChat chat in filteredChats)
                try
                {
                    await Task.Delay(500);
                    await Context.BotClient.SendMessage(chat.ChatId, msg, ParseMode.Html);
                    sent += 1;
                }
                catch (ApiRequestException reqEx)
                {
                    _logger.LogError(reqEx, "Telegram rejected a broadcast message in MsgCommand");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to send a broadcast message in MsgCommand");
                }

            await Context.BotClient.SendMessage(adminUser.TelegramId, $"Завершено. Успешно отправлено в {sent}/{filteredChats.Count} чатов", ParseMode.Html);
        }
        else if (parameters[0] == "me")
        {
            var msg = string.Join(" ", parameters[1..]);
            await Context.Reply.SendAsync(msg);
        }
        else if (parameters[0] == "to")
        {
            var chatId = long.Parse(parameters[1]);
            int? messageId = parameters[2] == "null" ? null : int.Parse(parameters[2]);
            var msg = string.Join(" ", parameters[3..]);

            await Context.BotClient.SendMessage(chatId, msg, ParseMode.Html, messageId, linkPreviewOptions: null);
        }
        else if (parameters[0] == "check")
        {
            if (parameters[1] == "all")
            {
                var chats = 0;
                foreach (TelegramChat chat in _database.TelegramChats)
                    try
                    {
                        await Task.Delay(500);
                        ChatMember chatMember = await Context.BotClient.GetChatMember(chat.ChatId, Context.BotClient.BotId);
                        if (chatMember.Status is ChatMemberStatus.Administrator or ChatMemberStatus.Member) chats += 1;
                    }
                    catch (ApiRequestException reqEx)
                    {
                        _logger.LogError(reqEx, "Telegram rejected a chat membership check in MsgCommand");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to check chat membership in MsgCommand");
                        await Context.Update.ReplyAsync(
                            Context.BotClient,
                            "Не удалось проверить один из чатов. Подробности сохранены в журнале ошибок.");
                    }

                await Context.Reply.SendAsync(LocalizationMessageHelper.AdminChatsSummary(language, $"{chats}", $"{_database.TelegramChats.Count()}"));
            }
        }
        else
        {
            await Context.Reply.SendAsync(language.admin_unknownCommand);
        }
    }
}

