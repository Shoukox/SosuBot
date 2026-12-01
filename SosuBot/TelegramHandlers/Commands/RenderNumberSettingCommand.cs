using SosuBot.Database;
using SosuBot.Database.Database.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Localization;
using SosuBot.TelegramHandlers.Abstract;
using System.Globalization;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

/// <summary>
/// A command that sets one number of the user's render settings (<c>/scroll 25</c>, <c>/cursor 1.5</c>): usage
/// without a number, an error outside <see cref="Minimum" />–<see cref="Maximum" />, otherwise the new value.
/// </summary>
public abstract class RenderNumberSettingCommand(BotContext database) : CommandBase<Message>
{
    protected abstract string CommandName { get; }
    protected abstract double Minimum { get; }
    protected abstract double Maximum { get; }

    /// <summary>Two example values for the usage text.</summary>
    protected abstract (string Whole, string Fraction) Examples { get; }

    protected abstract string InvalidText(ILocalization language);
    protected abstract string UpdatedText(ILocalization language);
    protected abstract void Apply(RenderSettings settings, double value);

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        string[] parameters = Context.Update.Text!.GetCommandParameters()!;
        if (parameters.Length == 0)
        {
            await Context.Reply.SendAsync($"{CommandName} <i>number</i>\n" +
                                          $"{CommandName} {Examples.Whole}\n" +
                                          $"{CommandName} {Examples.Fraction}");
            return;
        }

        if (!double.TryParse(parameters[0], CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value) ||
            value < Minimum || value > Maximum)
        {
            await Context.Reply.SendAsync(InvalidText(language));
            return;
        }

        await Context.Reply.WaitAsync();

        OsuUser? osuUserInDatabase = await database.OsuUsers.FindAsync(Context.Update.From!.Id);
        if (osuUserInDatabase is null)
        {
            await Context.Reply.SendAsync(language.error_userNotSetHimself);
            return;
        }

        Apply(osuUserInDatabase.RenderSettings, value);
        await Context.Reply.SendAsync(UpdatedText(language).Fill([value.ToString(CultureInfo.InvariantCulture)]));
    }
}

public sealed class RenderScrollSpeedCommand(BotContext database) : RenderNumberSettingCommand(database)
{
    public static readonly string[] Commands = ["/scroll"];
    public static readonly string Description = "изменить скорость прокрутки для рендера";

    protected override string CommandName => Commands[0];
    protected override double Minimum => 1;
    protected override double Maximum => 40;
    protected override (string Whole, string Fraction) Examples => ("25", "25.5");
    protected override string InvalidText(ILocalization language) => language.render_settings_invalidScrollSpeed;
    protected override string UpdatedText(ILocalization language) => language.render_settings_scrollSpeedUpdated;
    protected override void Apply(RenderSettings settings, double value) => settings.ManiaScrollSpeed = value;
}

public sealed class RenderCursorSizeCommand(BotContext database) : RenderNumberSettingCommand(database)
{
    public static readonly string[] Commands = ["/cursor"];
    public static readonly string Description = "изменить размер курсора для рендера";

    protected override string CommandName => Commands[0];
    protected override double Minimum => 0.1;
    protected override double Maximum => 2;
    protected override (string Whole, string Fraction) Examples => ("1", "1.5");
    protected override string InvalidText(ILocalization language) => language.render_settings_invalidCursorSize;
    protected override string UpdatedText(ILocalization language) => language.render_settings_cursorSizeUpdated;
    protected override void Apply(RenderSettings settings, double value) => settings.CursorSize = value;
}
