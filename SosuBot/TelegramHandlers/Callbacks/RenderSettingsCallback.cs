using Microsoft.Extensions.DependencyInjection;
using SosuBot.Database;
using SosuBot.Database.Database.Models;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.TelegramHandlers.Abstract;
using System.Globalization;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace SosuBot.TelegramHandlers.Callbacks;

public class RenderSettingsCallback(ReplayRenderService replayRenderService, BotContext database) : CommandBase<CallbackQuery>
{
    public static readonly string Command = "rs";
    private readonly ReplayRenderService _replayRenderService = replayRenderService;
    private readonly BotContext _database = database;

    private long _chatId;
    private OsuUser _osuUser = null!;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        var parameters = Context.Update.Data!.Split(' ');

        string? settingValue = null;
        if (parameters.Length >= 3)
        {
            settingValue = string.Join(" ", parameters[2..]);
        }

        _chatId = Context.Update.Message!.Chat.Id;
        if (_chatId != Context.Update.From.Id)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        OsuUser? osuUser = await _database.OsuUsers.FindAsync(_chatId);
        if (osuUser == null)
        {
            await Context.Reply.AnswerAsync(language.error_userNotSetHimself);
            return;
        }
        _osuUser = osuUser;

        var settingName = parameters[1];
        Func<Task> executeTask = settingName switch
        {
            "general-volume" => GeneralVolume,
            "music-volume" => MusicVolume,
            "background" => BackgroundDim,
            "skip-intro" => SkipIntro,
            "effects-volume" => EffectsVolume,
            "skin" => () => Skin(settingValue),
            "hit-error-meter" => HitErrorMeter,
            "aim-error-meter" => AimErrorMeter,
            "motion-blur" => MotionBlur,
            "hp-bar" => HpBar,
            "pp" => ShowPP,
            "hit-counter" => HitCounter,
            "ignore-fails" => IgnoreFails,
            "video" => Video,
            "storyboard" => Storyboard,
            "mods" => Mods,
            "key-overlay" => KeyOverlay,
            "combo" => Combo,
            "leaderboard" => Leaderboard,
            "strain-graph" => StrainGraph,
            "beatmap-colors" => BeatmapColors,
            "beatmap-hitsounds" => BeatmapHitsounds,
            "experimental-renderer" => ExperimentalRenderer,
            "scroll-speed" => ScrollSpeed,
            "scroll-direction" => ScrollDirection,
            "cursor-size" => CursorSize,
            "resolution" => Resolution,
            "preset" => () => Preset(settingValue),
            "home" => Home,
            "reset-settings" => ResetSettings,
            // setters
            "set-general-volume" => () => SetGeneralVolume(settingValue),
            "set-music-volume" => () => SetMusicVolume(settingValue),
            "set-effects-volume" => () => SetEffectsVolume(settingValue),
            "set-background" => () => SetBackgroundDim(settingValue),
            "ss" => () => SetSkin(settingValue),
            "set-custom-skin" => () => SetCustomSkin(settingValue),
            _ => () => Task.CompletedTask
        };

        await executeTask();
    }
    async Task ResetSettings()
    {
        _osuUser.RenderSettings = new();
        await Home();
    }
    async Task Home()
    {
        ILocalization language = Context.GetLocalization();
        await Context.BotClient.EditMessageText(_chatId, Context.Update.Message!.Id, language.render_settings_title, replyMarkup: OsuHelper.GetRenderSettingsMarkup(_osuUser, language));
    }

    Task GeneralVolume() => PercentMenu("set-general-volume", _osuUser.RenderSettings.GeneralVolume, 0.1,
        Context.GetLocalization().render_settings_generalVolume);

    Task SetGeneralVolume(string? settingValue)
    {
        _osuUser.RenderSettings.GeneralVolume = ParseShare(settingValue);
        return GeneralVolume();
    }

    Task MusicVolume() => PercentMenu("set-music-volume", _osuUser.RenderSettings.MusicVolume, 0.1,
        Context.GetLocalization().render_settings_musicVolume);

    Task SetMusicVolume(string? settingValue)
    {
        _osuUser.RenderSettings.MusicVolume = ParseShare(settingValue);
        return MusicVolume();
    }

    Task EffectsVolume() => PercentMenu("set-effects-volume", _osuUser.RenderSettings.SampleVolume, 0.1,
        Context.GetLocalization().render_settings_effectsVolume);

    Task SetEffectsVolume(string? settingValue)
    {
        _osuUser.RenderSettings.SampleVolume = ParseShare(settingValue);
        return EffectsVolume();
    }

    Task BackgroundDim() => PercentMenu("set-background", _osuUser.RenderSettings.BackgroundDim, 0.05,
        Context.GetLocalization().render_settings_backgroundDim);

    Task SetBackgroundDim(string? settingValue)
    {
        _osuUser.RenderSettings.BackgroundDim = ParseShare(settingValue);
        return BackgroundDim();
    }

    /// <summary>
    /// The menu of one percentage setting: every <paramref name="step" /> from it up to 100%, five a row, the current
    /// value ticked, and «back». A button sends <c>rs {setter} {share}</c>.
    /// </summary>
    private async Task PercentMenu(string setter, double current, double step, string title)
    {
        int count = (int)Math.Round(1 / step);
        int currentIndex = (int)Math.Round(current / step) - 1;
        InlineKeyboardButton[][] rows = Enumerable.Range(0, count)
            .Select(i =>
            {
                double share = Math.Round((i + 1) * step, 2);
                string label = (i == currentIndex ? Emojis.CheckMarkEmoji : "") +
                               (share * 100).ToString("0", CultureInfo.InvariantCulture) + "%";
                return InlineKeyboardButton.WithCallbackData(label,
                    $"{Command} {setter} {share.ToString(CultureInfo.InvariantCulture)}");
            })
            .Chunk(5)
            .Append([InlineKeyboardButton.WithCallbackData(Context.GetLocalization().common_back, $"{Command} home")])
            .ToArray();

        await Context.BotClient.EditMessageText(_chatId, Context.Update.Message!.Id, title,
            replyMarkup: new InlineKeyboardMarkup(rows));
    }

    /// <summary>A share from a percentage button, within 0–1.</summary>
    private static double ParseShare(string? settingValue) =>
        Math.Clamp(double.Parse(settingValue ?? throw new ArgumentNullException(nameof(settingValue)),
            CultureInfo.InvariantCulture), 0, 1);

    async Task SkipIntro()
    {
        _osuUser.RenderSettings.SkipIntro = !_osuUser.RenderSettings.SkipIntro;
        await Home();
    }

    async Task Skin(string? settingValue)
    {
        if (settingValue is null) throw new NullReferenceException();
        int.TryParse(settingValue, out int page);
        if (page <= 0)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        IEnumerable<string>? availableSkins = await _replayRenderService.GetAvailableSkins();
        if (availableSkins is null)
        {
            await Context.Reply.AnswerAsync(Context.GetLocalization().render_settings_serverOfflineUseSetSkin);
            return;
        }

        IReadOnlyList<RenderSkin> skins =
            RenderSkinList.Build(availableSkins, _osuUser.UploadedSkins, _osuUser.RenderSettings.SkinName);
        int totalPages = (int)Math.Ceiling(skins.Count / 7.0);
        List<RenderSkin> pageSkins = skins.Skip((page - 1) * 7).Take(7).ToList();
        if (pageSkins.Count == 0)
        {
            await Context.Reply.AnswerAsync();
            return;
        }

        IEnumerable<InlineKeyboardButton[]> availableSkinsAsIkm = pageSkins.Select(skin => new InlineKeyboardButton[]
        {
            InlineKeyboardButton.WithCallbackData(
                (skin.IsSelected ? Emojis.CheckMarkEmoji : "") + (skin.IsOwn ? Emojis.StarEmoji : "") + skin.Name,
                $"rs ss {skin.Name}")
        });

        var ikm = new InlineKeyboardMarkup(
           [.. availableSkinsAsIkm,
            [InlineKeyboardButton.WithCallbackData("<", $"rs skin {page-1}"), InlineKeyboardButton.WithCallbackData($"{page}/{totalPages}", $"dummy"), InlineKeyboardButton.WithCallbackData(">", $"rs skin {page+1}")],
            [InlineKeyboardButton.WithCallbackData(Context.GetLocalization().render_settings_pickCustomSkin, $"rs set-custom-skin")],
            [InlineKeyboardButton.WithCallbackData(Context.GetLocalization().common_back, $"rs home")]
           ]
        );
        await Context.BotClient.EditMessageText(_chatId, Context.Update.Message!.Id, Context.GetLocalization().render_settings_pickSkin, replyMarkup: ikm);
    }

    async Task SetSkin(string? settingValue)
    {
        if (settingValue is null) throw new NullReferenceException();

        _osuUser.RenderSettings.SkinName = RenderSkinList.ToSkinName(settingValue);

        int.TryParse(Context.Update.Message!.ReplyMarkup!.InlineKeyboard.First(m => m.Any(m => m.Text is "<")).First().CallbackData!.Split(' ').Last(), out int pageBefore);
        int currentPage = pageBefore + 1;
        await Skin(currentPage.ToString());
    }

    async Task SetCustomSkin(string? settingData)
    {
        await Context.Reply.AnswerAsync(Context.GetLocalization().render_settings_useSetSkin);
    }

    async Task Resolution()
    {
        RenderSettings settings = _osuUser.RenderSettings;
        (settings.VideoWidth, settings.VideoHeight) = RenderLimits.IsHeavy(settings)
            ? (RenderLimits.DefaultWidth, RenderLimits.DefaultHeight)
            : (RenderLimits.HighWidth, RenderLimits.HighHeight);
        await Home();
    }

    async Task Preset(string? settingValue)
    {
        if (int.TryParse(settingValue, out int preset))
            _osuUser.SwitchRenderPreset(preset);
        await Home();
    }

    async Task HitErrorMeter()
    {
        _osuUser.RenderSettings.HitErrorMeter = !_osuUser.RenderSettings.HitErrorMeter;
        await Home();
    }

    async Task AimErrorMeter()
    {
        _osuUser.RenderSettings.AimErrorMeter = !_osuUser.RenderSettings.AimErrorMeter;
        await Home();
    }

    async Task MotionBlur()
    {
        _osuUser.RenderSettings.MotionBlur = !_osuUser.RenderSettings.MotionBlur;
        await Home();

        if (_osuUser.RenderSettings.MotionBlur)
            await Context.Reply.AnswerAsync(Context.GetLocalization().render_settings_motionBlurOnlyDanser, showAlert: true);
    }

    async Task HpBar()
    {
        _osuUser.RenderSettings.HPBar = !_osuUser.RenderSettings.HPBar;
        await Home();
    }

    async Task ShowPP()
    {
        _osuUser.RenderSettings.ShowPP = !_osuUser.RenderSettings.ShowPP;
        await Home();
    }

    async Task HitCounter()
    {
        _osuUser.RenderSettings.HitCounter = !_osuUser.RenderSettings.HitCounter;
        await Home();
    }

    async Task IgnoreFails()
    {
        _osuUser.RenderSettings.IgnoreFailsInReplays = !_osuUser.RenderSettings.IgnoreFailsInReplays;
        await Home();
    }

    async Task Video()
    {
        _osuUser.RenderSettings.Video = !_osuUser.RenderSettings.Video;
        await Home();
    }

    async Task Storyboard()
    {
        _osuUser.RenderSettings.Storyboard = !_osuUser.RenderSettings.Storyboard;
        await Home();
    }

    async Task Mods()
    {
        _osuUser.RenderSettings.Mods = !_osuUser.RenderSettings.Mods;
        await Home();
    }

    async Task KeyOverlay()
    {
        _osuUser.RenderSettings.KeyOverlay = !_osuUser.RenderSettings.KeyOverlay;
        await Home();
    }

    async Task Combo()
    {
        _osuUser.RenderSettings.Combo = !_osuUser.RenderSettings.Combo;
        await Home();
    }

    async Task Leaderboard()
    {
        _osuUser.RenderSettings.Leaderboard = !_osuUser.RenderSettings.Leaderboard;
        await Home();
    }

    async Task StrainGraph()
    {
        _osuUser.RenderSettings.StrainGraph = !_osuUser.RenderSettings.StrainGraph;
        await Home();
    }

    async Task BeatmapColors()
    {
        _osuUser.RenderSettings.BeatmapColors = !_osuUser.RenderSettings.BeatmapColors;
        await Home();
    }

    async Task BeatmapHitsounds()
    {
        _osuUser.RenderSettings.BeatmapHitsounds = !_osuUser.RenderSettings.BeatmapHitsounds;
        await Home();
    }

    async Task ExperimentalRenderer()
    {
        _osuUser.RenderSettings.UseExperimentalRenderer = !_osuUser.RenderSettings.UseExperimentalRenderer;
        await Home();
    }

    async Task ScrollSpeed()
    {
        await Context.Reply.AnswerAsync(Context.GetLocalization().render_settings_useScrollSpeed, showAlert: true);
    }

    async Task CursorSize()
    {
        await Context.Reply.AnswerAsync(Context.GetLocalization().render_settings_useCursorChange, showAlert: true);
    }
    async Task ScrollDirection()
    {
        _osuUser.RenderSettings.ManiaScrollDirectionUp = !_osuUser.RenderSettings.ManiaScrollDirectionUp;
        await Home();
    }
}

