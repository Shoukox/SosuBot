using System.Text;
using SosuBot.Localization;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.Helpers.OutputText;

/// <summary>
/// /help as a menu: a short message with a button per category (<see cref="ILocalization.help_categories" />); a
/// category shows its commands with what they do and an example to copy.
/// </summary>
public static class HelpMenu
{
    public const string CallbackCommand = "help";
    public const string Home = "home";

    /// <summary>The category the button stands for; <c>null</c> for the start of the menu or an unknown one.</summary>
    public static HelpCategory? Find(ILocalization language, string? key) =>
        language.help_categories.FirstOrDefault(category => category.Key == key);

    /// <summary>The categories two in a row, the shown one marked; inside a category a button back to the start.</summary>
    public static InlineKeyboardMarkup Keyboard(ILocalization language, HelpCategory? shown = null)
    {
        List<InlineKeyboardButton[]> rows = language.help_categories
            .Select(category => InlineKeyboardButton.WithCallbackData(
                category == shown ? $"• {category.Title}" : category.Title, $"{CallbackCommand} {category.Key}"))
            .Chunk(2)
            .ToList();
        if (shown is not null)
            rows.Add([InlineKeyboardButton.WithCallbackData(language.help_back, $"{CallbackCommand} {Home}")]);
        return new InlineKeyboardMarkup(rows);
    }

    /// <summary>The category's commands in HTML: how to write each, what it does and an example in tap-to-copy code.</summary>
    public static string Text(ILocalization language, HelpCategory category)
    {
        var text = new StringBuilder($"<b>{category.Title.Escape()}</b>");
        foreach (HelpEntry entry in category.Entries)
        {
            text.Append($"\n\n<b>{entry.Usage.Escape()}</b>\n{entry.Description.Escape()}");
            if (entry.Example is { } example)
                text.Append($"\n<i>{language.help_example.Escape()}:</i> <code>{example.Escape()}</code>");
        }

        return text.ToString();
    }

    /// <summary>The three characters Telegram's HTML needs escaped; emoji and other letters stay as they are.</summary>
    private static string Escape(this string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
