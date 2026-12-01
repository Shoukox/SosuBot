using Microsoft.EntityFrameworkCore;
using SosuBot.Database;
using SosuBot.Database.Database.Models;
using SosuBot.Database.Models;
using SosuBot.Helpers.OutputText;
using SosuBot.Localization.Languages;
using SosuBot.Services;
using SosuBot.TelegramHandlers.Abstract;
using SosuBot.TelegramHandlers.Callbacks;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>Render presets, the skin list of /settings and what a render costs.</summary>
public sealed class RenderSettingsTests
{
    [Fact]
    public void EachPresetKeepsItsOwnSettings()
    {
        var user = new OsuUser();
        user.RenderSettings.SkinName = "first.osk";

        user.SwitchRenderPreset(2);
        Assert.Equal("default", user.RenderSettings.SkinName);
        user.RenderSettings.SkinName = "second.osk";

        user.SwitchRenderPreset(1);
        Assert.Equal("first.osk", user.RenderSettings.SkinName);
        user.SwitchRenderPreset(2);
        Assert.Equal("second.osk", user.RenderSettings.SkinName);
        Assert.Equal(2, user.RenderPresets.Active);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    public void SwitchingToTheActiveOrAnUnknownPresetChangesNothing(int preset)
    {
        var user = new OsuUser();
        user.RenderSettings.SkinName = "first.osk";

        user.SwitchRenderPreset(preset);

        Assert.Equal((1, "first.osk"), (user.RenderPresets.Active, user.RenderSettings.SkinName));
        Assert.Empty(user.RenderPresets.Inactive);
    }

    [Fact]
    public void TheMenuStartsWithTheResolutionAndEndsWithThePresets()
    {
        var user = new OsuUser();
        user.SwitchRenderPreset(3);

        InlineKeyboardButton[][] rows = OsuHelper.GetRenderSettingsMarkup(user, new English()).InlineKeyboard
            .Select(row => row.ToArray()).ToArray();

        Assert.Equal("Resolution: 1280x720", Assert.Single(rows[0]).Text);
        Assert.Equal(["Preset 1", "Preset 2", "✅Preset 3"], rows[^1].Select(button => button.Text));
        Assert.Equal(["rs preset 1", "rs preset 2", "rs preset 3"], rows[^1].Select(button => button.CallbackData));
    }

    [Fact]
    public void TheMenuTicksBeatmapColorsAndHitsoundsOnTheirOwn()
    {
        var user = new OsuUser();
        user.RenderSettings.BeatmapHitsounds = true;

        Dictionary<string, string> buttons = OsuHelper.GetRenderSettingsMarkup(user, new English()).InlineKeyboard
            .SelectMany(row => row).ToDictionary(button => button.CallbackData!, button => button.Text);

        Assert.Equal("Beatmap Colours", buttons["rs beatmap-colors"]);
        Assert.Equal("✅Beatmap Hitsounds", buttons["rs beatmap-hitsounds"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyTurningMotionBlurOnWarnsThatItIsForDanser(bool wasOn)
    {
        var language = new English();
        var user = new OsuUser { TelegramId = 7 };
        user.RenderSettings.MotionBlur = wasOn;
        // The tracked user is found without a query, so the database is never reached.
        await using var database = new BotContext(new DbContextOptionsBuilder<BotContext>().UseNpgsql("Host=unused").Options);
        database.Attach(user);
        var press = new CallbackQuery
        {
            Id = "press", Data = "rs motion-blur", From = new User { Id = 7, FirstName = "A" },
            Message = new Message { Id = 1, Chat = new Chat { Id = 7 } }
        };
        var reply = new RecordingCommandReply();

        await new CommandPipeline(new InMemoryCommandRateLimits()).RunAsync(new RenderSettingsCallback(null!, database),
            new CommandContext<CallbackQuery>(new FakeBotClient(), press, reply, () => language, CancellationToken.None));

        Assert.Equal(!wasOn, user.RenderSettings.MotionBlur);
        (string? Text, bool ShowAlert)[] expected = wasOn ? [] : [(language.render_settings_motionBlurOnlyDanser, true)];
        Assert.Equal(expected, reply.Answers);
    }

    [Fact]
    public void TheSelectedSkinComesFirstThenOwnOnesThenTheBuiltInThenTheRestByName()
    {
        IReadOnlyList<RenderSkin> skins = RenderSkinList.Build(
            ["zeta.osk", "mine-old.osk", "Beta.osk", "alpha.osk", "mine-new.osk", "default.osk"],
            ["mine-new.osk", "mine-old.osk", "deleted.osk"],
            "zeta.osk");

        Assert.Equal(["zeta", "mine-new", "mine-old", "default", "alpha", "Beta"], skins.Select(skin => skin.Name));
        Assert.Equal(["mine-new", "mine-old"], skins.Where(skin => skin.IsOwn).Select(skin => skin.Name));
        Assert.Equal("zeta", Assert.Single(skins, skin => skin.IsSelected).Name);
    }

    [Fact]
    public void ASelectedSkinTheServerDoesNotHaveIsNotListed()
    {
        IReadOnlyList<RenderSkin> skins = RenderSkinList.Build(["alpha.osk"], [], "deleted.osk");

        Assert.Equal(["default", "alpha"], skins.Select(skin => skin.Name));
        Assert.DoesNotContain(skins, skin => skin.IsSelected);
    }

    [Theory]
    [InlineData("default", "default")]
    [InlineData("alpha", "alpha.osk")]
    public void OnlyTheBuiltInSkinIsSavedWithoutItsExtension(string listed, string saved) =>
        Assert.Equal(saved, RenderSkinList.ToSkinName(listed));

    [Fact]
    public void AnUploadedSkinMovesToTheFrontWithoutRepeating()
    {
        var user = new OsuUser();
        user.RememberUploadedSkin("a.osk");
        user.RememberUploadedSkin("b.osk");
        user.RememberUploadedSkin("a.osk");

        Assert.Equal(["a.osk", "b.osk"], user.UploadedSkins);
    }

    [Theory]
    [InlineData(720, 1, 1200, 30, 20)]
    [InlineData(1080, 2, 2000, 15, 10)]
    public void AHeavyRenderCountsTwiceAndMayBeHalfAsLong(int height, int cost, int timeout, int danser, int experimental)
    {
        var settings = new RenderSettings { VideoHeight = height };
        bool heavy = RenderLimits.IsHeavy(settings);

        Assert.Equal(cost, RenderLimits.Cost(settings));
        Assert.Equal(timeout, RenderLimits.Timeout(settings).TotalSeconds);
        Assert.Equal(danser, RenderLimits.MaximumLength(heavy, experimentalRenderer: false).TotalMinutes);
        Assert.Equal(experimental, RenderLimits.MaximumLength(heavy, experimentalRenderer: true).TotalMinutes);
    }
}
