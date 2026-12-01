using Microsoft.Extensions.DependencyInjection;
using SosuBot.Beatmaps;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using System.Globalization;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class RandomBeatmapCommand(BeatmapLookup beatmapLookup, BeatmapsService beatmapsService) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/rnd"];
    public static readonly string Description = "случайная карта osu! по режиму";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();
        string[] parameters = (Context.Update.Text!.GetCommandParameters() ?? [])
            .Where(parameter => !string.IsNullOrWhiteSpace(parameter))
            .ToArray();

        if (parameters.Length > 1)
        {
            await Context.Reply.SendAsync($"{language.error_argsLength}\n{language.randomBeatmap_usage}");
            return;
        }

        Playmode playmode = Playmode.Osu;
        if (parameters.Length == 1)
        {
            Playmode? ruleset = Modes.Parse(parameters[0]);
            if (ruleset is null)
            {
                await Context.Reply.SendAsync(language.error_modeIncorrect);
                return;
            }

            playmode = ruleset.Value;
        }

        int? beatmapId = await beatmapsService.GetRandomCachedBeatmapIdAsync(playmode, Context.CancellationToken);
        if (beatmapId is null)
        {
            await Context.Reply.SendAsync(LocalizationMessageHelper.RandomBeatmapNoCachedBeatmaps(language, playmode.ToGamemode()));
            return;
        }

        await beatmapLookup
            .RememberAsync(Context.Update.Chat.Id, beatmapId.Value, Context.CancellationToken);

        await Context.Reply.SendAsync($"{OsuConstants.BaseBeatmapUrl}{beatmapId}",
            linkPreviewEnabled: true);
    }
}
