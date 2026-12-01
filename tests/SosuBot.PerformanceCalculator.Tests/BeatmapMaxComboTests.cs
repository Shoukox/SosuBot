using System.Text.Json;
using osu.Game.Rulesets.Scoring;
using SosuBot.Extensions;
using Xunit;
using ApiScore = OsuApi.BanchoV2.Models.Score;
using ApiScoreStatistics = OsuApi.BanchoV2.Models.ScoreStatistics;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>
/// The beatmap's maximum combo from a score's <c>maximum_statistics</c>, on real scores from the osu! website. For
/// stable scores it is the website's <c>max_combo</c> of the beatmap; lazer counts mania long notes differently.
/// </summary>
public sealed class BeatmapMaxComboTests
{
    [Theory]
    // [4K] FANTASY (4983215): the website's max_combo is 5834; osu!lazer gives each of its 840 long notes 2 combo.
    [InlineData("""{"perfect":4757,"legacy_combo_increase":1077}""", 5834)]
    [InlineData("""{"perfect":5597,"ignore_hit":1680}""", 5597)]
    // Remembrance (5064561), max_combo 2695: stable counts slider ticks and ends as legacy combo, lazer as hit results.
    [InlineData("""{"great":2131,"legacy_combo_increase":564}""", 2695)]
    [InlineData("""{"great":2131,"ignore_hit":362,"large_bonus":12,"small_bonus":20,"large_tick_hit":202,"slider_tail_hit":362}""", 2695)]
    // fayew's cup (5073559), max_combo 201: tiny droplets give no combo.
    [InlineData("""{"great":156,"ignore_hit":59,"large_tick_hit":45,"small_tick_hit":294}""", 201)]
    // kantan.mp3 (5383737), max_combo 154: drum roll and swell bonuses give no combo.
    [InlineData("""{"great":154,"ignore_hit":74,"large_bonus":3}""", 154)]
    public void TheMaximumComboIsTheOneTheScoresClientCounts(string maximumStatistics, int maxCombo)
    {
        ApiScore score = new()
        {
            MaxCombo = 100,
            MaximumStatistics = JsonSerializer.Deserialize<ApiScoreStatistics>(maximumStatistics)
        };

        Assert.Equal(maxCombo, score.BeatmapMaxCombo());
        Assert.Equal($"100x/{maxCombo}", score.ComboOutOfMaximum());
    }

    [Fact]
    public void WithoutMaximumStatisticsOnlyTheComboIsShown()
    {
        Assert.Null(new ApiScore { MaxCombo = 412 }.BeatmapMaxCombo());
        Assert.Null(new ApiScore { MaxCombo = 412, MaximumStatistics = new ApiScoreStatistics() }.BeatmapMaxCombo());
        Assert.Equal("412", new ApiScore { MaxCombo = 412 }.ComboOutOfMaximum());
    }

    [Fact]
    public void TheConversionKeepsTheLegacyComboIncrease() =>
        Assert.Equal(564, new ApiScoreStatistics { LegacyComboIncrease = 564 }.ToStatistics()[HitResult.LegacyComboIncrease]);
}
