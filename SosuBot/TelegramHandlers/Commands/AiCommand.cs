using SosuBot.Database;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Services;
using SosuBot.Services.Ai;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

/// <summary>
/// Talks to the AI persona, like <c>/c ai</c>. Only admins can use it while it is in development; everyone else is
/// told so.
/// </summary>
public sealed class AiCommand(AiChatResponder aiChatResponder, BotContext database) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/ai"];
    public static readonly string Description = "поговорить с ИИ (в разработке)";

    private readonly AiChatResponder _aiChatResponder = aiChatResponder;
    private readonly BotContext _database = database;

    public override async Task ExecuteAsync()
    {
        // Everything after the command, line breaks included; a bare "/ai" in reply to a message asks about it.
        string prompt = AiChatMemory.ExtractAiCommandPrompt(AiChatMemory.TextWithLinks(Context.Update)!) ?? "";
        AiResponseOutcome outcome = await _aiChatResponder.RespondAsync(Context.BotClient, Context.Update, prompt,
            _database, Context.CancellationToken);
        if (outcome == AiResponseOutcome.Denied)
            await Context.Reply.SendAsync(Context.GetLocalization().ai_inDevelopment);
    }
}
