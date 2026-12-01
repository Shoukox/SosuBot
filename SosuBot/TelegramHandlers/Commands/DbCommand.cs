using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Database.Extensions;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using System.Text;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class DbCommand(BotContext database) : CommandBase<Message>
{
    private readonly BotContext _database = database;

    public static readonly string[] Commands = ["/db"];
    public static readonly string Description = "служебная команда базы данных";

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        OsuUser? osuUserInDatabase = await _database.OsuUsers.FindAsync(Context.Update.From!.Id);
        if (osuUserInDatabase is null || !osuUserInDatabase.IsAdmin)
        {
            await Context.Reply.SendAsync(language.admin_accessDenied);
            return;
        }

        var parameters = Context.Update.Text!.GetCommandParameters()!;

        if (parameters[0] == "count")
        {
            int count;
            if (parameters[1] == "users") count = _database.OsuUsers.Count();
            else if (parameters[1] == "chats") count = _database.TelegramChats.Count();
            else if (parameters[1] == "groups") count = _database.TelegramChats.Count(m => m.ChatId < 0);
            else throw new NotImplementedException();

            await Context.Reply.SendAsync(LocalizationMessageHelper.AdminCountFormat(language, parameters[1], $"{count}"));
        }
        else if (parameters[0] == "astext")
        {
            MemoryStream stream;
            if (parameters[1] == "users")
            {
                var tableText = _database.OsuUsers.ToReadfriendlyTableString();
                stream = new MemoryStream(Encoding.Default.GetBytes(tableText));
            }
            else if (parameters[1] == "chats")
            {
                var tableText = _database.TelegramChats.ToReadfriendlyTableString();
                stream = new MemoryStream(Encoding.Default.GetBytes(tableText));
            }
            else
            {
                throw new NotImplementedException();
            }

            await Context.Reply.SendDocumentAsync(InputFile.FromStream(stream, "table.txt"));
        }
        else if (parameters[0] == "query")
        {
            var query = string.Join(" ", parameters[1..]);
            List<List<string>> response = _database.RawSqlQuery(query);

            await Context.Reply.SendDocumentAsync(new InputFileStream(TextHelper.TextToStream(TextHelper.GetReadfriendlyTable(response))));
        }
        else
        {
            throw new NotImplementedException();
        }
    }
}

