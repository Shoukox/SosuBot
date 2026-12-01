using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;
using osu.Game.Scoring.Legacy;
using OsuParsers.Replays;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.PerformanceCalculator;
using GameMod = osu.Game.Rulesets.Mods.Mod;
using LegacyMods = OsuParsers.Enums.Mods;
using OnlineScore = OsuApi.BanchoV2.Models.Score;

namespace SosuBot.Replays;

/// <summary>What <see cref="ReplayFile.Read" /> made of a file: the replay, or why it is not one.</summary>
/// <param name="Exception">What the decoder threw, for the log.</param>
public sealed record ReplayReadResult(ReplayFile? Replay, string? Problem, Exception? Exception = null);

/// <summary>
///     An .osr file, read once with everything the bot needs from it: who played what with which mods, the hit
///     counts as each ruleset scores them, the scoring system and the full result when the file carries one. The
///     file comes from strangers, so the size and the compressed osu!lazer block are limited.
/// </summary>
public sealed record ReplayFile
{
    /// <summary>Real replays are well under a megabyte; anything bigger is not worth reading.</summary>
    public const long MaximumBytes = 10 * 1024 * 1024;

    /// <summary>Replays written by osu!lazer have versions from 30000000 on; older ones come from stable.</summary>
    public const int FirstLazerVersion = 30_000_000;

    // Legacy mod bits in the order players write them; NC and PF replace DT and SD.
    private static readonly (LegacyMods Mod, string Acronym)[] ModAcronyms =
    [
        (LegacyMods.Easy, "EZ"), (LegacyMods.NoFail, "NF"), (LegacyMods.HalfTime, "HT"),
        (LegacyMods.Hidden, "HD"), (LegacyMods.FadeIn, "FI"), (LegacyMods.HardRock, "HR"),
        (LegacyMods.Nightcore, "NC"), (LegacyMods.DoubleTime, "DT"), (LegacyMods.Flashlight, "FL"),
        (LegacyMods.Perfect, "PF"), (LegacyMods.SuddenDeath, "SD"), (LegacyMods.SpunOut, "SO"),
        (LegacyMods.Relax, "RX"), (LegacyMods.Relax2, "AP"), (LegacyMods.TouchDevice, "TD"),
        (LegacyMods.Random, "RD"), (LegacyMods.Key1, "1K"), (LegacyMods.Key2, "2K"), (LegacyMods.Key3, "3K"),
        (LegacyMods.Key4, "4K"), (LegacyMods.Key5, "5K"), (LegacyMods.Key6, "6K"), (LegacyMods.Key7, "7K"),
        (LegacyMods.Key8, "8K"), (LegacyMods.Key9, "9K"), (LegacyMods.ScoreV2, "SV2")
    ];

    private ReplayFile()
    {
    }

    public required Playmode Mode { get; init; }
    public required string? PlayerName { get; init; }

    /// <summary>MD5 of the beatmap file the replay was played on; osu! finds the beatmap by it.</summary>
    public required string? BeatmapChecksum { get; init; }

    public required ScoringSystem ScoringSystem { get; init; }

    /// <summary>The mods as players write them: "HD", "NC" (never "DT" with it), "PF" (never "SD").</summary>
    public required IReadOnlyList<string> Mods { get; init; }

    /// <summary>The mods to calculate the play with: without TD/SV2/RD, with Classic for stable plays.</summary>
    public required GameMod[] CalculationMods { get; init; }

    /// <summary>The legacy hit counts as the hit results the ruleset scores (no slider ends or ticks).</summary>
    public required IReadOnlyDictionary<HitResult, int> Statistics { get; init; }

    public required int Combo { get; init; }
    public required long Score { get; init; }

    /// <summary>Accuracy (0..1) from the legacy hit counts, for when the play cannot be evaluated.</summary>
    public required double LegacyAccuracy { get; init; }

    /// <summary>The legacy score id on the osu! servers; zero or negative for a play never submitted.</summary>
    public required long? OnlineId { get; init; }

    /// <summary>The full result osu!lazer stored in the file; <c>null</c> for stable replays and failed plays.</summary>
    public required ReplayFullResult? FullResult { get; init; }

    /// <summary>
    ///     Whether the play was passed, as osu!lazer wrote it in the file; <c>null</c> when the file does not say. A
    ///     stable replay does not, and <see cref="PlayEvaluator" /> tells a failed one by its hit results.
    /// </summary>
    public required bool? Passed { get; init; }

    /// <summary>
    ///     The grade of a passed play the way the osu! API writes it (<c>XH</c>, <c>X</c>, <c>SH</c>, <c>S</c>, <c>A</c>
    ///     … <c>D</c>, or <c>F</c> when the file says the play failed): osu!lazer's from the file, otherwise worked out
    ///     from the hit counts by osu!stable's rules.
    /// </summary>
    public required string Rank { get; init; }

    /// <summary>How long the replay runs, up to its last frame.</summary>
    public required TimeSpan Length { get; init; }

    public static ReplayReadResult Read(byte[] file)
    {
        if (file.LongLength > MaximumBytes)
            return new ReplayReadResult(null, $"the file is larger than {MaximumBytes / 1024 / 1024} MB");

        Replay replay;
        try
        {
            // OsuParsers fails on lazer's decimal life bar times, so it reads a copy with whole milliseconds.
            using var stream = new MemoryStream(ReplayFileCompatibility.NormalizeLifeBar(file), writable: false);
            replay = OsuParsers.Decoders.ReplayDecoder.Decode(stream);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new ReplayReadResult(null, "the file is not a readable replay", exception);
        }

        Playmode mode = Modes.FromId((int)replay.Ruleset) ?? Playmode.Osu;
        ScoringSystem scoringSystem = replay.OsuVersion < FirstLazerVersion ? ScoringSystem.Stable : ScoringSystem.Lazer;
        string[] acronyms = Acronyms(replay.Mods);
        // Stable plays are scored as Classic, the same way osu! counts them on the website.
        string calculationMods = string.Concat(acronyms.Where(acronym => acronym is not ("TD" or "SV2" or "RD"))) +
                                 (scoringSystem == ScoringSystem.Stable ? "CL" : "");
        calculationMods.TryParseMods(mode, out GameMod[] mods);
        ReplayFileScore fileScore = ReplayFileCompatibility.ReadScore(file);
        ScoreRank? lazerRank = fileScore.LazerScore?.Rank;

        return new ReplayReadResult(new ReplayFile
        {
            Mode = mode,
            PlayerName = replay.PlayerName,
            BeatmapChecksum = replay.BeatmapMD5Hash,
            ScoringSystem = scoringSystem,
            Mods = acronyms,
            CalculationMods = mods,
            Statistics = LegacyStatistics(replay, mode),
            Combo = replay.Combo,
            Score = replay.ReplayScore,
            LegacyAccuracy = AccuracyOf(replay, mode),
            OnlineId = fileScore.OnlineId,
            FullResult = FullResultOf(fileScore.LazerScore, mode),
            Passed = lazerRank is { } rank ? rank != ScoreRank.F : null,
            Rank = lazerRank?.ToString() ?? StableRank(replay, mode, acronyms),
            Length = TimeSpan.FromMilliseconds(replay.ReplayFrames.Count > 0
                ? Math.Max(0, replay.ReplayFrames.Max(frame => frame.Time))
                : 0)
        }, null);
    }

    /// <summary>The play to evaluate, with the full result from the file or, failing that, from the osu! servers.</summary>
    public Play ToPlay(ReplayFullResult? fromServer) =>
        Play.FromReplay(Mode, CalculationMods, Statistics, Combo, ScoringSystem == ScoringSystem.Stable,
            FullResult ?? fromServer, Passed);

    /// <summary>
    ///     The full result the osu! servers keep for <see cref="OnlineId" />. A replay can claim any id, so the score
    ///     counts only when it was set on the same beatmap with the same combo; failed plays stay an estimate.
    /// </summary>
    public ReplayFullResult? MatchOnlineScore(OnlineScore score, int beatmapId)
    {
        if (score.Passed == false || score.Statistics is null || score.MaximumStatistics is null ||
            score.BeatmapId != beatmapId || score.MaxCombo != Combo)
            return null;

        return new ReplayFullResult(score.Statistics.ToStatistics(), score.MaximumStatistics.ToStatistics(),
            (score.Mods ?? []).ToOsuMods(Mode),
            score.LegacyTotalScore is { } legacyScore and <= long.MaxValue ? (long)legacyScore : null);
    }

    private static ReplayFullResult? FullResultOf(LegacyReplaySoloScoreInfo? score, Playmode mode)
    {
        // Failed plays have no pp on the website and stay an estimate.
        if (score is null || score.Rank == ScoreRank.F || score.Statistics.Count == 0 ||
            score.MaximumStatistics.Count == 0)
            return null;

        Ruleset ruleset = OsuRulesets.Of(mode);
        GameMod[] mods = score.Mods.Select(mod => mod.ToMod(ruleset)).ToArray();
        return mods.Any(mod => mod is UnknownMod)
            ? null
            : new ReplayFullResult(score.Statistics, score.MaximumStatistics, mods, null);
    }

    private static string[] Acronyms(LegacyMods mods)
    {
        List<string> acronyms = ModAcronyms.Where(pair => mods.HasFlag(pair.Mod)).Select(pair => pair.Acronym).ToList();
        if (acronyms.Contains("NC"))
            acronyms.Remove("DT");
        if (acronyms.Contains("PF"))
            acronyms.Remove("SD");
        return acronyms.ToArray();
    }

    private static Dictionary<HitResult, int> LegacyStatistics(Replay replay, Playmode mode) => Hits.FromLegacy(
        new LegacyHits(replay.Count300, replay.Count100, replay.Count50, replay.CountGeki, replay.CountKatu, replay.CountMiss),
        mode);

    /// <summary>
    ///     osu!stable's grade from the hit counts: by the share of 300s in osu! and taiko, by accuracy in catch and
    ///     mania. Hidden and Flashlight (and Fade In in mania) make SS and S silver.
    /// </summary>
    private static string StableRank(Replay replay, Playmode mode, string[] mods)
    {
        double accuracy = AccuracyOf(replay, mode);
        string rank;
        if (mode is Playmode.Catch or Playmode.Mania)
        {
            (double s, double a, double b, double c) = mode == Playmode.Catch ? (0.98, 0.94, 0.9, 0.85) : (0.95, 0.9, 0.8, 0.7);
            rank = accuracy >= 1 ? "X" : accuracy > s ? "S" : accuracy > a ? "A" : accuracy > b ? "B" : accuracy > c ? "C" : "D";
        }
        else
        {
            int total = replay.Count300 + replay.Count100 + replay.Count50 + replay.CountMiss;
            double greats = total > 0 ? (double)replay.Count300 / total : 0;
            double mehs = total > 0 ? (double)replay.Count50 / total : 0;
            bool noMiss = replay.CountMiss == 0;
            rank = total > 0 && replay.Count300 == total ? "X"
                : greats > 0.9 && mehs <= 0.01 && noMiss ? "S"
                : greats > 0.8 && noMiss || greats > 0.9 ? "A"
                : greats > 0.7 && noMiss || greats > 0.8 ? "B"
                : greats > 0.6 ? "C"
                : "D";
        }

        bool silver = mods.Contains("HD") || mods.Contains("FL") || mode == Playmode.Mania && mods.Contains("FI");
        return silver && rank is "X" or "S" ? rank + "H" : rank;
    }

    private static double AccuracyOf(Replay replay, Playmode mode)
    {
        double n300 = replay.Count300, n100 = replay.Count100, n50 = replay.Count50, misses = replay.CountMiss;
        double geki = replay.CountGeki, katu = replay.CountKatu;
        (double hit, double total) = mode switch
        {
            Playmode.Taiko => (n300 + n100 / 2, n300 + n100 + misses),
            Playmode.Catch => (n300 + n100 + n50, n300 + n100 + n50 + katu + misses),
            Playmode.Mania => ((geki + n300) * 300 + katu * 200 + n100 * 100 + n50 * 50,
                (geki + n300 + katu + n100 + n50 + misses) * 300),
            _ => (n300 * 300 + n100 * 100 + n50 * 50, (n300 + n100 + n50 + misses) * 300)
        };
        return total > 0 ? hit / total : 0;
    }
}
