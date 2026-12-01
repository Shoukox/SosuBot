using OsuApi.BanchoV2.Users.Models;
using SosuBot.Calculators;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>The test adapter of the beatmap file seam: <c>testdata/beatmaps/&lt;id&gt;.osu</c>.</summary>
internal sealed class FixtureBeatmaps : IBeatmapFileSource
{
    public Task<Stream> OpenAsync(int beatmapId, string? checksum, CancellationToken cancellationToken) =>
        Task.FromResult<Stream>(File.OpenRead(PathOf(beatmapId)));

    /// <summary>The osu! API's description of a fixture beatmap, read from its file.</summary>
    public static BeatmapExtended Describe(int beatmapId, int objectsAtLeast = 0)
    {
        string[] lines = File.ReadAllLines(PathOf(beatmapId));
        int mode = int.Parse(lines.FirstOrDefault(line => line.StartsWith("Mode:"))?[5..].Trim() ?? "0");
        int hitObjects = Array.IndexOf(lines, "[HitObjects]");
        int[] types = lines.Skip(hitObjects + 1).Where(line => line.Contains(','))
            .Select(line => int.Parse(line.Split(',')[3])).ToArray();
        int circles = types.Count(type => (type & 1) != 0);
        int sliders = types.Count(type => (type & (2 | 128)) != 0);
        int spinners = types.Count(type => (type & 8) != 0);

        return new BeatmapExtended
        {
            Id = beatmapId,
            ModeInt = mode,
            CountCircles = circles,
            CountSliders = sliders,
            // A long beatmap is made by claiming extra spinners, which no combo or count rule reads.
            CountSpinners = Math.Max(spinners, objectsAtLeast - circles - sliders),
            CS = 4, AR = 5, Accuracy = 5, Drain = 5
        };
    }

    private static string PathOf(int beatmapId) =>
        Path.Combine(AppContext.BaseDirectory, "testdata", "beatmaps", $"{beatmapId}.osu");
}
