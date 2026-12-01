using Microsoft.Extensions.Logging;
using OsuApi.BanchoV2;
using SosuBot.Beatmaps;
using SosuBot.Calculators;
using SosuBot.Helpers;
using SosuBot.Players;
using SosuBot.Services;

namespace SosuBot.TelegramHandlers.Commands;

/// <summary>
/// /last, /l and /ll in a chat that chose pictures in /start: a score card for each recent score
/// (<see cref="OsuLastCommand.MaxScoreCards" /> at most). It has no command of its own.
/// </summary>
public sealed class OsuLastPictureCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper,
    ILogger<OsuLastCommand> logger, PlayEvaluator playEvaluator, BeatmapLookup beatmapLookup, PlayerLookup playerLookup,
    ScoreCardService scoreCards)
    : OsuLastCommand(osuApiV2, scoreHelper, cachingHelper, logger, playEvaluator, beatmapLookup, playerLookup,
        scoreCards: scoreCards);

/// <summary>/lastpassed in a chat that chose pictures in /start: score cards of the recent passed scores.</summary>
public sealed class OsuLastPassedPictureCommand(BanchoApiV2 osuApiV2, ScoreHelper scoreHelper, CachingHelper cachingHelper,
    ILogger<OsuLastCommand> logger, PlayEvaluator playEvaluator, BeatmapLookup beatmapLookup, PlayerLookup playerLookup,
    ScoreCardService scoreCards)
    : OsuLastCommand(osuApiV2, scoreHelper, cachingHelper, logger, playEvaluator, beatmapLookup, playerLookup,
        onlyPassed: true, scoreCards: scoreCards);
