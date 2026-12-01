using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using SosuBot.Beatmaps;
using SosuBot.Calculators;
using SosuBot.Helpers;
using SosuBot.Players;

namespace SosuBot.TelegramHandlers.Commands;

public sealed class OsuLastWithCoverCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper, ILogger<OsuLastCommand> logger, PlayEvaluator playEvaluator, BeatmapLookup beatmapLookup, PlayerLookup playerLookup)
    : OsuLastCommand(osuApiV2, scoreHelper, cachingHelper, logger, playEvaluator, beatmapLookup, playerLookup, sendCover: true)
{
    public new static readonly string[] Commands = ["/last", "/l"];
    public new static readonly string Description = "[osuname] [count] последние игры с обложкой карты";
}
