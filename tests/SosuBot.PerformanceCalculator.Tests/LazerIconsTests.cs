using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SosuBot.Graphics;
using SosuBot.Graphics.Models;
using Xunit;

namespace SosuBot.PerformanceCalculator.Tests;

/// <summary>Mods and grades drawn from osu!lazer's own textures and fonts.</summary>
public sealed class LazerIconsTests
{
    private static string Draw(Action<IImageProcessingContext> draw)
    {
        using Image<Rgba32> image = new(320, 140);
        image.Mutate(draw);
        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return Convert.ToHexString(stream.ToArray());
    }

    [Fact]
    public void EveryGradeHasItsOwnBadge()
    {
        string[] badges = new[] { "XH", "X", "SH", "S", "A", "B", "C", "D", "F" }
            .Select(rank => Draw(context => LazerIcons.DrawRank(context, rank, 10, 10, 60)))
            .ToArray();

        Assert.Equal(badges.Length, badges.Distinct().Count());
    }

    [Fact]
    public void ACustomSettingWidensTheModAndMarksIt()
    {
        ModBadge plain = TestMods.Badges("DT")[0], custom = TestMods.Badges("DT:1.2")[0];

        Assert.True(custom.Customised);
        Assert.False(plain.Customised);
        Assert.True(LazerIcons.ModWidth(custom, 50) > LazerIcons.ModWidth(plain, 50));
        Assert.NotEqual(Draw(context => LazerIcons.DrawMod(context, plain, 10, 30, 50)),
            Draw(context => LazerIcons.DrawMod(context, custom, 10, 30, 50)));
    }

    [Fact]
    public void AModWithoutAnIconIsWrittenByItsAcronym()
    {
        ModBadge unknown = TestMods.Badges("ZZ")[0];

        Assert.Null(unknown.Icon);
        Assert.NotEqual(Draw(_ => { }), Draw(context => LazerIcons.DrawMod(context, unknown, 10, 30, 50)));
    }
}
