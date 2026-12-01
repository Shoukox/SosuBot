using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using SosuBot.Helpers.OutputText;
using Xunit;
using ApiMod = OsuApi.BanchoV2.Models.Mod;

namespace SosuBot.PerformanceCalculator.Tests;

public class ModsTextTests
{
    [Fact]
    public void ClassicIsTheScoringSystemAndNotWritten()
    {
        ApiMod[] mods = [new() { Acronym = "HD" }, new() { Acronym = "CL" }];

        Assert.Equal("HD", ModsText.Of(mods));
        Assert.Equal(["HD"], ModsText.Acronyms(mods));
        Assert.True(ModsText.ScoredOnStable(mods));
    }

    [Fact]
    public void NoModsOrOnlyClassicIsNM()
    {
        Assert.Equal("NM", ModsText.Of((ApiMod[]?)null));
        Assert.Equal("NM", ModsText.Of(new ApiMod[] { new() { Acronym = "CL" } }));
        Assert.Equal("NM", ModsText.Of(Array.Empty<Mod>()));
    }

    [Fact]
    public void OsusOwnModsAreWrittenTheSameWay()
    {
        var doubleTime = new OsuModDoubleTime();
        doubleTime.SpeedChange.Value = 1.2;

        Assert.Equal("HDDT(1.2x)", ModsText.Of(new Mod[] { new OsuModHidden(), doubleTime, new OsuModClassic() }));
        Assert.Equal("DT", ModsText.Of(new Mod[] { new OsuModDoubleTime() }));
    }
}
