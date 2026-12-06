using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SosuBot.Database.Models;
using SosuBot.Graphics;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization;
using SosuBot.Localization.Languages;
using SosuBot.Services.StartupServices;
using SosuBot.TelegramHandlers.Commands;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>/start with its setup questions and /help as a menu of categories.</summary>
public sealed class StartAndHelpTests
{
    private const long BotId = 42;

    // Registered but kept out of /help on purpose (see AGENTS.md): admin tools, commands Telegram broke and
    // the ones the owner keeps out of the menu (/videopreview, the picture commands /userp and /scorep, /ll).
    private static readonly string[] HiddenCommands =
        ["/c", "/db", "/del", "/msg", "/userw", "/lw", "/postvideo", "/ai", "/videopreview", "/getskin",
         "/userp", "/ll", "/scorep"];

    public static TheoryData<string> Languages => new() { nameof(Russian), nameof(English), nameof(Deutsch) };

    private static ILocalization Language(string name) => name switch
    {
        nameof(English) => new English(),
        nameof(Deutsch) => new Deutsch(),
        _ => new Russian()
    };

    [Theory]
    [MemberData(nameof(Languages))]
    public void HelpDescribesEveryCommandOfTheMenuAndNoHiddenOne(string name)
    {
        string usages = string.Join("\n", Language(name).help_categories.SelectMany(category => category.Entries)
            .Select(entry => entry.Usage));
        var menu = (BotCommand[])typeof(ConfigureBotService)
            .GetField("BotCommands", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

        Assert.NotEmpty(menu);
        foreach (BotCommand command in menu)
            Assert.Matches($@"(?<![\w/])/{Regex.Escape(command.Command)}(?![\w])", usages);
        foreach (string hidden in HiddenCommands)
            Assert.DoesNotMatch($@"(?<![\w/]){Regex.Escape(hidden)}(?![\w])", usages);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryLanguageHasTheSameCategoriesThatFitAMessage(string name)
    {
        ILocalization language = Language(name);

        Assert.Equal(new Russian().help_categories.Select(category => category.Key),
            language.help_categories.Select(category => category.Key));
        foreach (HelpCategory category in language.help_categories)
        {
            Assert.True(HelpMenu.Text(language, category).Length < 4096, $"{category.Key} fits one message");
            Assert.All(HelpMenu.Keyboard(language, category).InlineKeyboard.SelectMany(row => row),
                button => Assert.True(Encoding.UTF8.GetByteCount(button.CallbackData!) <= 64));
        }
    }

    [Fact]
    public void ACategoryShowsItsCommandsWithExamplesAndAWayBack()
    {
        var language = new English();
        HelpCategory scores = HelpMenu.Find(language, "scores")!;

        string text = HelpMenu.Text(language, scores);
        InlineKeyboardButton[] inside = HelpMenu.Keyboard(language, scores).InlineKeyboard.SelectMany(row => row).ToArray();
        InlineKeyboardButton[] home = HelpMenu.Keyboard(language).InlineKeyboard.SelectMany(row => row).ToArray();

        Assert.StartsWith("<b>🎯 Scores</b>", text);
        Assert.Contains("<b>/last [nickname] [count], /l</b>", text);
        Assert.Contains("<i>Example:</i> <code>/last mrekk 3</code>", text);
        Assert.Contains(inside, button => button.Text == "• 🎯 Scores" && button.CallbackData == "help scores");
        Assert.Equal("help home", inside[^1].CallbackData);
        Assert.Equal(language.help_categories.Count, home.Length);
        Assert.Null(HelpMenu.Find(language, HelpMenu.Home));
    }

    [Fact]
    public void ExamplesAreEscapedForHtml()
    {
        var category = new HelpCategory("x", "X & Y", [new HelpEntry("/a <b>", "c > d", "/e & f")]);

        Assert.Equal("<b>X &amp; Y</b>\n\n<b>/a &lt;b&gt;</b>\nc &gt; d\n<i>Example:</i> <code>/e &amp; f</code>",
            HelpMenu.Text(new English(), category));
    }

    [Fact]
    public async Task StartWelcomesWithAButtonToTheQuestions()
    {
        var language = new English();

        List<string> replies = await TestCommands.RunAsync(new StartCommand(), "/start", language);
        List<string> help = await TestCommands.RunAsync(new HelpCommand(), "/help", language);

        Assert.Equal([language.start_welcome], replies);
        Assert.Equal([language.help_intro], help);
        Assert.Equal("start style", StartOnboarding.ContinueKeyboard(language).InlineKeyboard.Single().Single().CallbackData);
        Assert.Equal(["start text", "start pictures"],
            StartOnboarding.ReplyStyleKeyboard(language).InlineKeyboard.SelectMany(row => row).Select(button => button.CallbackData));
    }

    [Theory]
    [InlineData("text", ReplyStyle.Text)]
    [InlineData("pictures", ReplyStyle.Pictures)]
    [InlineData("style", null)]
    [InlineData(null, null)]
    public void OnlyTheAnswerButtonsChooseAReplyStyle(string? answer, ReplyStyle? style) =>
        Assert.Equal(style, StartOnboarding.ParseReplyStyle(answer));

    [Theory]
    [MemberData(nameof(Languages))]
    public void AReplyToTheNicknameQuestionInAnyLanguageIsTheNickname(string name)
    {
        string question = Language(name).start_nicknameQuestion;

        Assert.True(StartOnboarding.IsNicknameAnswer(Reply("mrekk", question, BotId), BotId));
        Assert.False(StartOnboarding.IsNicknameAnswer(Reply("mrekk", question, authorId: 7), BotId));
        Assert.False(StartOnboarding.IsNicknameAnswer(Reply("mrekk", "something else", BotId), BotId));
        Assert.False(StartOnboarding.IsNicknameAnswer(Reply(" ", question, BotId), BotId));
        Assert.False(StartOnboarding.IsNicknameAnswer(new Message { Text = "mrekk", Chat = new Chat { Id = 1 } }, BotId));
    }

    /// <summary>Telegram cuts the text of a callback popup at 200 characters.</summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public void TheSettingsPopupForNonAdminsFitsAPopup(string languageName)
    {
        ILocalization language = Language(languageName);

        Assert.InRange(language.group_settingsOnlyForAdmins.Length, 1, 200);
    }

    [Fact]
    public void TheExamplesPictureHasItsSizeEvenWithoutTheExamples()
    {
        using MemoryStream picture = new ReplyStyleExamplesGenerator().Generate(null, "broken"u8.ToArray(), "Text", "Picture");
        using Image<Rgba32> image = Image.Load<Rgba32>(picture);

        Assert.Equal(ReplyStyleExamplesGenerator.Width, image.Width);
        Assert.Equal(ReplyStyleExamplesGenerator.Height, image.Height);
    }

    private static Message Reply(string text, string question, long authorId) => new()
    {
        Text = text,
        Chat = new Chat { Id = 1 },
        ReplyToMessage = new Message { Text = question, From = new User { Id = authorId, FirstName = "Bot" }, Chat = new Chat { Id = 1 } }
    };
}
