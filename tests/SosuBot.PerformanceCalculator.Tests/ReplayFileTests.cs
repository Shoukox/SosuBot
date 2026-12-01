using System.Buffers.Binary;
using System.Text;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using OsuParsers.Replays;
using OsuParsers.Replays.Objects;
using SharpCompress.Compressors.LZMA;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Replays;
using Xunit;
using LegacyMods = OsuParsers.Enums.Mods;
using OnlineScore = OsuApi.BanchoV2.Models.Score;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>Reading .osr files sent by strangers, through <see cref="ReplayFile.Read" /> only.</summary>
public sealed class ReplayFileTests
{
    private const int StableVersion = 20230621;
    private const int LazerVersion = 30000019;

    // The score block of a real replay exported from osu!lazer 2026.1117.0.
    private static readonly byte[] LazerScoreBlock = Convert.FromBase64String(
        "XQAAIAD8AQAAAAAAAAA9gz1B7QDP+Zy5wqoiPzNq2O+c33eovA+/4n4FScRLay0GSG4P9ilLCDqmqbexMeDmP9/VTAtRFnDkgXUQ0wYx+KdV" +
        "2eEcjlaNEiZO0D6ZUpTOHfDgl9UPWaEWo+gWQ3oyeACgqE1cfUBv+AkzDBIhPflkdAPkrO43k8F7NS3B0c+WMBbERxAbQt9e+jy7PQamFNRc" +
        "Nn8gC6e2U7lSIYMUGj4u3rQvPRuKvM1a/41HU76D6QCRL9PQge3tc4rXsalZ+3pI3zBsHTligGRKTfhspRcTwrNpP5laKagroDZGP7gRFKQQ" +
        "VpO4SAA=");

    [Fact]
    public void AStableReplayIsReadWithEverythingTheBotNeeds()
    {
        ReplayFile replay = Read(Osr(version: StableVersion, mods: LegacyMods.Hidden | LegacyMods.DoubleTime,
            onlineId: 4856655554));

        Assert.Equal(Playmode.Osu, replay.Mode);
        Assert.Equal("Guest", replay.PlayerName);
        Assert.Equal("0123456789abcdef0123456789abcdef", replay.BeatmapChecksum);
        Assert.Equal(ScoringSystem.Stable, replay.ScoringSystem);
        Assert.Equal(["HD", "DT"], replay.Mods);
        // Stable plays are calculated as Classic, like on the website.
        Assert.Equal(["HD", "DT", "CL"], replay.CalculationMods.Select(mod => mod.Acronym));
        Assert.Equal(
            new Dictionary<HitResult, int> { [HitResult.Great] = 939, [HitResult.Ok] = 334, [HitResult.Meh] = 13, [HitResult.Miss] = 12 },
            replay.Statistics);
        Assert.Equal(415, replay.Combo);
        Assert.Equal(340319, replay.Score);
        Assert.Equal((939 * 300 + 334 * 100 + 13 * 50) / (1298.0 * 300), replay.LegacyAccuracy, 10);
        Assert.Equal(4856655554, replay.OnlineId);
        Assert.Null(replay.FullResult);
        Assert.Equal(TimeSpan.FromMilliseconds(3000), replay.Length);
    }

    [Fact]
    public void ALazerReplayCarriesItsFullResult()
    {
        ReplayFile replay = Read(Osr(version: LazerVersion, onlineId: -1, lazerBlock: LazerScoreBlock));

        Assert.Equal(ScoringSystem.Lazer, replay.ScoringSystem);
        Assert.Empty(replay.CalculationMods);
        Assert.Equal(-1, replay.OnlineId);
        Assert.NotNull(replay.FullResult);
        Assert.Equal(283, replay.FullResult.Statistics[HitResult.SliderTailHit]);
        Assert.Equal(292, replay.FullResult.MaximumStatistics[HitResult.SliderTailHit]);
        // The file's result wins over one from the servers.
        Assert.Same(replay.FullResult.Statistics, replay.ToPlay(null).Statistics);
    }

    [Fact]
    public void AFailedLazerPlayStaysAnEstimate()
    {
        const string failed = """{"rank":"F","statistics":{"great":10},"maximum_statistics":{"great":10},"mods":[]}""";
        const string passed = """{"rank":"A","statistics":{"great":10},"maximum_statistics":{"great":10},"mods":[]}""";

        ReplayFile failedReplay = Read(Osr(version: LazerVersion, lazerBlock: LzmaBlock(failed)));
        ReplayFile passedReplay = Read(Osr(version: LazerVersion, lazerBlock: LzmaBlock(passed)));

        Assert.Null(failedReplay.FullResult);
        Assert.False(failedReplay.Passed);
        Assert.Equal("F", failedReplay.Rank);
        Assert.NotNull(passedReplay.FullResult);
        Assert.True(passedReplay.Passed);
        Assert.Equal("A", passedReplay.Rank);
    }

    [Fact]
    public void AFailedPlayIsEvaluatedAsFailedEvenWithAResultFromTheServers()
    {
        const string failed = """{"rank":"F","statistics":{"great":10},"maximum_statistics":{"great":10},"mods":[]}""";
        ReplayFile replay = Read(Osr(version: LazerVersion, lazerBlock: LzmaBlock(failed)));
        var fromServer = new ReplayFullResult(new Dictionary<HitResult, int> { [HitResult.Great] = 10 },
            new Dictionary<HitResult, int> { [HitResult.Great] = 10 }, [], null);

        Play play = replay.ToPlay(fromServer);

        Assert.False(play.Passed);
        Assert.False(play.MayHaveFailed);
        Assert.Null(play.MaximumStatistics);
        Assert.Same(replay.Statistics, play.Statistics);
    }

    [Fact]
    public void AStableReplayMayHaveFailedWithoutSayingSo()
    {
        ReplayFile replay = Read(Osr(version: StableVersion));

        Assert.Null(replay.Passed);
        Assert.True(replay.ToPlay(null).MayHaveFailed);
        Assert.True(replay.ToPlay(null).Passed);
    }

    [Theory]
    [InlineData(Playmode.Osu, 100, 0, 0, 0, 0, 0, LegacyMods.None, "X")]
    [InlineData(Playmode.Osu, 100, 0, 0, 0, 0, 0, LegacyMods.Hidden, "XH")]
    [InlineData(Playmode.Osu, 95, 5, 0, 0, 0, 0, LegacyMods.None, "S")]
    [InlineData(Playmode.Osu, 95, 5, 0, 0, 0, 0, LegacyMods.Flashlight, "SH")]
    [InlineData(Playmode.Osu, 95, 4, 0, 1, 0, 0, LegacyMods.None, "A")] // a miss takes S away
    [InlineData(Playmode.Osu, 95, 0, 5, 0, 0, 0, LegacyMods.None, "A")] // so do more than 1% of 50s
    [InlineData(Playmode.Osu, 939, 334, 13, 12, 0, 0, LegacyMods.Hidden, "C")]
    [InlineData(Playmode.Osu, 50, 50, 0, 0, 0, 0, LegacyMods.None, "D")]
    [InlineData(Playmode.Taiko, 85, 15, 0, 0, 0, 0, LegacyMods.None, "A")]
    [InlineData(Playmode.Catch, 99, 0, 0, 1, 0, 0, LegacyMods.None, "S")]
    [InlineData(Playmode.Catch, 93, 0, 0, 7, 0, 0, LegacyMods.None, "B")]
    [InlineData(Playmode.Mania, 50, 0, 0, 0, 50, 0, LegacyMods.FadeIn, "XH")]
    [InlineData(Playmode.Mania, 98, 2, 0, 0, 0, 0, LegacyMods.None, "S")]
    [InlineData(Playmode.Mania, 80, 0, 0, 0, 0, 20, LegacyMods.None, "A")]
    public void AStableReplayIsGradedByStableRules(Playmode mode, int n300, int n100, int n50, int misses, int geki,
        int katu, LegacyMods mods, string rank)
    {
        ReplayFile replay = Read(Osr(mode: mode, version: StableVersion, mods: mods, change: file =>
        {
            (file.Count300, file.Count100, file.Count50, file.CountMiss) =
                ((ushort)n300, (ushort)n100, (ushort)n50, (ushort)misses);
            (file.CountGeki, file.CountKatu) = ((ushort)geki, (ushort)katu);
        }));

        Assert.Equal(rank, replay.Rank);
    }

    [Theory]
    [InlineData(LegacyMods.Hidden | LegacyMods.DoubleTime | LegacyMods.Nightcore, "HD NC", "HD NC CL")]
    [InlineData(LegacyMods.HardRock | LegacyMods.SuddenDeath | LegacyMods.Perfect, "HR PF", "HR PF CL")]
    [InlineData(LegacyMods.TouchDevice | LegacyMods.ScoreV2 | LegacyMods.Hidden, "HD TD SV2", "HD CL")]
    [InlineData(LegacyMods.None, "", "CL")]
    public void ModsAreReadAsPlayersWriteThem(LegacyMods mods, string written, string calculated)
    {
        ReplayFile replay = Read(Osr(version: StableVersion, mods: mods));

        Assert.Equal(written, string.Join(' ', replay.Mods));
        Assert.Equal(calculated, string.Join(' ', replay.CalculationMods.Select(mod => mod.Acronym)));
    }

    [Theory]
    [InlineData(Playmode.Taiko, "Great=939 Ok=334 Miss=12")]
    [InlineData(Playmode.Catch, "Great=939 LargeTickHit=334 SmallTickHit=13 SmallTickMiss=4 Miss=12")]
    [InlineData(Playmode.Mania, "Perfect=7 Great=939 Good=4 Ok=334 Meh=13 Miss=12")]
    public void HitCountsBecomeTheResultsEachRulesetScores(Playmode mode, string expected)
    {
        ReplayFile replay = Read(Osr(mode: mode, version: StableVersion));

        Assert.Equal(mode, replay.Mode);
        Assert.Equal(expected, string.Join(' ', replay.Statistics.Select(pair => $"{pair.Key}={pair.Value}")));
    }

    [Fact]
    public void LazerLifeBarTimesWithDecimalsAreRead()
    {
        byte[] file = ReplaceString(Osr(version: LazerVersion), "1000|1,", "1000.63|1,");

        Assert.Equal(TimeSpan.FromMilliseconds(3000), Read(file).Length);
    }

    [Theory]
    [InlineData("255.63|1,2334.5|0.94,4460|1,", "256|1,2334|0.94,4460|1,")]
    [InlineData("27083|1,", "27083|1,")]
    [InlineData("", "")]
    public void OnlyDecimalLifeBarTimesChange(string lifeBar, string expected) =>
        Assert.Equal(expected, ReplayFileCompatibility.NormalizeLifeBar(lifeBar));

    [Theory]
    [InlineData(4, 0xff)] // a dictionary of gigabytes
    [InlineData(10, 0xff)] // an unpacked size of terabytes
    [InlineData(20, 0x55)] // damaged compressed data
    public void DamagedLazerBlocksAreIgnoredAndTheIdSurvives(int offset, byte value)
    {
        byte[] block = LazerScoreBlock.ToArray();
        block[offset] = value;

        ReplayFile replay = Read(Osr(version: LazerVersion, onlineId: 77, lazerBlock: block));

        Assert.Equal(77, replay.OnlineId);
        Assert.Null(replay.FullResult);
    }

    [Fact]
    public void BrokenAndHugeFilesAreNotReplays()
    {
        byte[] file = Osr(version: LazerVersion, lazerBlock: LazerScoreBlock);

        // Cut inside the header or the frames: the file is not a replay.
        foreach (int length in new[] { 0, 1, 20, 60, 120 })
        {
            ReplayReadResult cut = ReplayFile.Read(file[..length]);
            Assert.Null(cut.Replay);
            Assert.NotNull(cut.Problem);
        }

        Assert.Null(ReplayFile.Read(Encoding.ASCII.GetBytes("not a replay")).Replay);
        ReplayReadResult huge = ReplayFile.Read(new byte[ReplayFile.MaximumBytes + 1]);
        Assert.Null(huge.Replay);
        Assert.Contains("larger", huge.Problem);
    }

    [Theory]
    [InlineData(5064561, 415, true)]
    [InlineData(1, 415, false)] // another beatmap
    [InlineData(5064561, 7, false)] // another play
    public void AnOnlineScoreMustBeTheSamePlayAsTheReplay(int beatmapId, int combo, bool matches)
    {
        ReplayFile replay = Read(Osr(version: StableVersion, onlineId: 123));
        var score = new OnlineScore
        {
            BeatmapId = beatmapId,
            MaxCombo = combo,
            Passed = true,
            LegacyTotalScore = 196948278,
            Statistics = new OsuApi.BanchoV2.Models.ScoreStatistics { Great = 2130, Ok = 1 },
            MaximumStatistics = new OsuApi.BanchoV2.Models.ScoreStatistics { Great = 2131 },
            Mods = [new OsuApi.BanchoV2.Models.Mod { Acronym = "CL" }]
        };

        ReplayFullResult? fullResult = replay.MatchOnlineScore(score, 5064561);

        Assert.Equal(matches, fullResult is not null);
        if (matches)
        {
            Assert.Equal(196948278, fullResult!.LegacyTotalScore);
            Assert.IsAssignableFrom<ModClassic>(Assert.Single(fullResult.Mods));
            Assert.Same(fullResult.Statistics, replay.ToPlay(fullResult).Statistics);
        }
    }

    private static ReplayFile Read(byte[] file)
    {
        ReplayReadResult result = ReplayFile.Read(file);
        Assert.True(result.Replay is not null, $"{result.Problem}: {result.Exception}");
        return result.Replay;
    }

    /// <summary>A whole .osr file written by OsuParsers, then the osu!lazer block when there is one.</summary>
    private static byte[] Osr(Playmode mode = Playmode.Osu, int version = StableVersion, LegacyMods mods = LegacyMods.None,
        long onlineId = 0, byte[]? lazerBlock = null, Action<Replay>? change = null)
    {
        var replay = new Replay
        {
            Ruleset = (OsuParsers.Enums.Ruleset)mode,
            OsuVersion = version,
            BeatmapMD5Hash = "0123456789abcdef0123456789abcdef",
            PlayerName = "Guest",
            ReplayMD5Hash = "fedcba9876543210fedcba9876543210",
            Count300 = 939,
            Count100 = 334,
            Count50 = 13,
            CountGeki = 7,
            CountKatu = 4,
            CountMiss = 12,
            ReplayScore = 340319,
            Combo = 415,
            Mods = mods,
            ReplayTimestamp = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc),
            OnlineId = onlineId,
            LifeFrames = [new LifeFrame { Time = 1000, Percentage = 1 }, new LifeFrame { Time = 2000, Percentage = 0.5f }],
            ReplayFrames =
            [
                new ReplayFrame { TimeDiff = 1000, X = 256, Y = 192 },
                new ReplayFrame { TimeDiff = 1000, X = 100, Y = 100 },
                new ReplayFrame { TimeDiff = 1000, X = 200, Y = 300 }
            ]
        };

        change?.Invoke(replay);
        string path = Path.GetTempFileName();
        try
        {
            replay.Save(path);
            byte[] file = File.ReadAllBytes(path);
            if (lazerBlock is null)
                return file;

            var withBlock = new byte[file.Length + sizeof(int) + lazerBlock.Length];
            file.CopyTo(withBlock, 0);
            BinaryPrimitives.WriteInt32LittleEndian(withBlock.AsSpan(file.Length), lazerBlock.Length);
            lazerBlock.CopyTo(withBlock, file.Length + sizeof(int));
            return withBlock;
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>An osu!lazer score block: LZMA properties, the unpacked size, then the packed JSON.</summary>
    private static byte[] LzmaBlock(string json)
    {
        byte[] content = Encoding.UTF8.GetBytes(json);
        using var packed = new MemoryStream();
        byte[] properties;
        using (LzmaStream lzma = LzmaStream.Create(new LzmaEncoderProperties(), false, packed))
        {
            lzma.Write(content);
            properties = lzma.Properties;
        }

        var block = new byte[properties.Length + sizeof(long) + packed.Length];
        properties.CopyTo(block, 0);
        BinaryPrimitives.WriteInt64LittleEndian(block.AsSpan(properties.Length), content.Length);
        packed.ToArray().CopyTo(block, properties.Length + sizeof(long));
        return block;
    }

    /// <summary>Replaces the beginning of a short osu! string (0x0b, one length byte, UTF-8) in a file.</summary>
    private static byte[] ReplaceString(byte[] file, string oldStart, string newStart)
    {
        byte[] oldBytes = Encoding.UTF8.GetBytes(oldStart);
        int start = file.AsSpan().IndexOf(oldBytes);
        Assert.True(start > 1 && file[start - 2] == 0x0b && file[start - 1] < 0x80, "the start of a short osu! string");

        byte[] newBytes = Encoding.UTF8.GetBytes(newStart);
        var length = (byte)(file[start - 1] - oldBytes.Length + newBytes.Length);
        return [..file[..(start - 1)], length, ..newBytes, ..file[(start + oldBytes.Length)..]];
    }
}
