using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using SosuBot.Beatmaps;
using SosuBot.Calculators;
using SosuBot.Helpers;
using SosuBot.Players;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuLastRichCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper, ILogger<OsuLastCommand> logger, PlayEvaluator playEvaluator, BeatmapLookup beatmapLookup, PlayerLookup playerLookup)
    : OsuLastCommand(osuApiV2, scoreHelper, cachingHelper, logger, playEvaluator, beatmapLookup, playerLookup, richMessage: true)
{
    public new static readonly string[] Commands = ["/lw"];
    public new static readonly string Description = "[osuname] [count] последние игры в виде rich-сообщения";
}
