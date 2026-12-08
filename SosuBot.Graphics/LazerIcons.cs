using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SosuBot.Graphics.Models;

namespace SosuBot.Graphics;

/// <summary>The textures and fonts of osu!lazer, read from its resources package (<c>ppy.osu.Game.Resources</c>).</summary>
internal static class LazerResources
{
    /// <summary>A file of osu!'s resources by its path there, such as <c>Textures/Icons/BeatmapDetails/mod-icon.png</c>.</summary>
    public static Stream Open(string path)
    {
        string name = "osu.Game.Resources." + path.Replace('/', '.');
        return osu.Game.Resources.OsuResources.ResourceAssembly.GetManifestResourceStream(name)
               ?? throw new FileNotFoundException($"osu! resource '{path}' was not found.", path);
    }

    public static Image<Rgba32> LoadImage(string path)
    {
        using Stream stream = Open(path);
        return SafeImageDecoding.Load(stream);
    }
}

/// <summary>
/// Mods and grades as osu!lazer draws them, for every card: a mod is <c>ModIcon</c> (the hexagon in the colour of the
/// mod's type, the mod's glyph, a custom setting on the dark extender and a cog when a setting is changed), a grade is
/// <c>DrawableRank</c> (a pill in the grade's colour with triangles and the letters in Venera). Sizes, colours and
/// fonts follow those two classes of osu! 2026.1124.0. Positions and sizes are in pixels: images ignore a drawing
/// transform, so a caller that draws in other units transforms them first.
/// </summary>
internal static class LazerIcons
{
    // ModIcon lays out an 80-unit square around the 135x100 background texture; here everything is in the texture's
    // pixels, so the texture's height is the icon's height.
    private const float ModTextureWidth = 135, ModTextureHeight = 100;
    private const float Unit = ModTextureWidth / 80;
    private const float ExtenderLeft = (80 - 22) * Unit, ExtenderWidth = 116 * Unit;

    // The texture fills the square's width, so its top is this far below the square's top.
    private const float TextureTopInSquare = (80 - 80 * ModTextureHeight / ModTextureWidth) / 2;

    // The cog of a changed setting: a circle of 20 units centred at (64, 14) in the square.
    private const float CogRadius = 10 * Unit, CogX = 64 * Unit, CogY = (14 - TextureTopInSquare) * Unit;

    /// <summary>How far above an icon's top the cog reaches, for the icon's height of 1.</summary>
    public const float ModOverhang = (CogRadius - CogY) / ModTextureHeight;

    private static readonly Lazy<Image<Rgba32>> ModBackground =
        new(() => LazerResources.LoadImage("Textures/Icons/BeatmapDetails/mod-icon.png"));

    private static readonly Lazy<Image<Rgba32>> ModExtender =
        new(() => LazerResources.LoadImage("Textures/Icons/BeatmapDetails/mod-icon-extender.png"));

    private static readonly Lazy<BitmapFont> VeneraBold = new(() => BitmapFont.Load("Venera/Venera-Bold"));
    private static readonly Lazy<BitmapFont> VeneraBlack = new(() => BitmapFont.Load("Venera/Venera-Black"));
    private static readonly Lazy<BitmapFont> TorusBold = new(() => BitmapFont.Load("Torus/Torus-Bold"));

    /// <summary>The width of a mod's icon <paramref name="height" /> pixels high, its extender included.</summary>
    public static float ModWidth(ModBadge mod, float height) =>
        (mod.Extra.Length > 0 ? ExtenderLeft + ExtenderWidth : ModTextureWidth) * height / ModTextureHeight;

    /// <summary>
    /// Draws a mod's icon with its top-left corner at (<paramref name="x" />, <paramref name="y" />); the cog of a
    /// changed setting reaches <see cref="ModOverhang" /> of the height above it.
    /// </summary>
    public static void DrawMod(IImageProcessingContext context, ModBadge mod, float x, float y, float height)
    {
        int overhang = (int)MathF.Ceiling(ModOverhang * height);
        using Image<Rgba32> icon = RenderMod(mod, height, overhang);
        context.DrawImage(icon, new Point((int)MathF.Round(x), (int)MathF.Round(y) - overhang), 1);
    }

    private static Image<Rgba32> RenderMod(ModBadge mod, float height, int overhang)
    {
        float k = height / ModTextureHeight;
        var icon = new Image<Rgba32>(Math.Max(1, (int)MathF.Ceiling(ModWidth(mod, height))),
            Math.Max(1, (int)MathF.Ceiling(height) + overhang));
        Rgba32 color = Color.ParseHex(mod.Color).ToPixel<Rgba32>();
        // osu!: the glyph is 10% of the way from black to the colour; the extender is the colour darkened by 2.8.
        Rgba32 dark = Scale(color, 0.1f), extender = Scale(color, 1 / 3.8f);

        if (mod.Extra.Length > 0)
        {
            // The extender keeps its shape in a box of 116x80 units, centred on the icon's middle.
            Image<Rgba32> texture = ModExtender.Value;
            float fit = Math.Min(ExtenderWidth / texture.Width, 80 * Unit / texture.Height);
            float width = texture.Width * fit, textureHeight = texture.Height * fit;
            DrawTinted(icon, texture, extender, ExtenderLeft * k + (ExtenderWidth - width) / 2 * k,
                overhang + (ModTextureHeight - textureHeight) / 2 * k, width * k, textureHeight * k);

            float size = 34 * Unit * k;
            float center = (ExtenderLeft + ExtenderWidth / 2 + 6 * Unit) * k;
            DrawCentred(icon, TorusBold.Value, mod.Extra, size, 0, center, overhang + height / 2, _ => color);
        }

        DrawTinted(icon, ModBackground.Value, color, 0, overhang, ModTextureWidth * k, height);

        // The glyph is flush with the hexagon, which is 131x92 of the texture's pixels.
        using Image<Rgba32>? glyph = CardDrawing.TryLoad(mod.Icon);
        if (glyph is not null)
        {
            DrawTinted(icon, glyph, dark, (ModTextureWidth - 131) / 2 * k, overhang + (ModTextureHeight - 92) / 2 * k,
                131 * k, 92 * k);
        }
        else
        {
            DrawCentred(icon, VeneraBlack.Value, mod.Acronym, 22 * Unit * k, 0, ModTextureWidth / 2 * k,
                overhang + height / 2, _ => dark);
        }

        if (mod.Customised)
        {
            var center = new PointF(CogX * k, overhang + CogY * k);
            icon.Mutate(image =>
            {
                image.Fill(new Rgba32(dark.R, dark.G, dark.B, 255), new EllipsePolygon(center, CogRadius * k));
                image.Fill(color, Cog(center, CogRadius * k * 0.6f));
                image.Fill(new Rgba32(dark.R, dark.G, dark.B, 255), new EllipsePolygon(center, CogRadius * k * 0.17f));
            });
        }

        return icon;
    }

    /// <summary>The width of a grade's badge <paramref name="height" /> pixels high.</summary>
    public static float RankWidth(float height) => height * 2;

    /// <summary>Draws the badge of a grade (XH, X, SH, S, A … F, as the osu! API writes it) with its top-left corner at (x, y).</summary>
    public static void DrawRank(IImageProcessingContext context, string? rank, float x, float y, float height)
    {
        using Image<Rgba32> badge = RenderRank(rank, height);
        context.DrawImage(badge, new Point((int)MathF.Round(x), (int)MathF.Round(y)), 1);
    }

    private static Image<Rgba32> RenderRank(string? rank, float height)
    {
        string key = rank?.Trim().ToUpperInvariant() ?? "F";
        (Rgba32 fill, Rgba32 top, Rgba32 bottom) = RankColors(key);
        int pixelsHigh = Math.Max(2, (int)MathF.Round(height));
        int pixelsWide = (int)MathF.Round(RankWidth(pixelsHigh));
        // DrawableRank is a 64x32 box.
        float u = pixelsHigh / 32f;
        var badge = new Image<Rgba32>(pixelsWide, pixelsHigh);
        IPath pill = CardDrawing.RoundedRectangle(0, 0, pixelsWide, pixelsHigh, pixelsHigh / 2f);

        badge.Mutate(image =>
        {
            image.Fill(fill, pill);
            Rgba32 darkShade = Scale(fill, 1 / 1.1f), lightShade = Scale(fill, 1.1f);
            image.Clip(pill, clipped =>
            {
                foreach ((PointF apex, float side, float shade) in Triangles(key))
                {
                    var at = new PointF(apex.X * 64 * u, apex.Y * 32 * u);
                    float width = side * u, triangleHeight = side * 0.866f * u;
                    clipped.Fill(Mix(darkShade, lightShade, shade), new Polygon(new LinearLineSegment(at,
                        new PointF(at.X + width / 2, at.Y + triangleHeight),
                        new PointF(at.X - width / 2, at.Y + triangleHeight))));
                }
            });
        });

        // The letters: Venera Bold 25, spaced by -3, 5 units of padding on top, centred with it, and a shadow of
        // black at 30% 0.08 of the size below.
        string letters = key switch { "XH" or "X" => "SS", "SH" => "S", "" => "F", _ => key };
        BitmapFont font = VeneraBold.Value;
        float size = 25 * u, spacing = -3 * u;
        float left = (pixelsWide - font.Width(letters, size, spacing)) / 2;
        float lineTop = (pixelsHigh - (size + 5 * u)) / 2 + 5 * u;
        font.Draw(badge, letters, left, lineTop + 0.08f * size, size, _ => new Rgba32(0, 0, 0, 77), spacing);
        font.Draw(badge, letters, left, lineTop, size, t => Mix(top, bottom, t), spacing);
        return badge;
    }

    /// <summary>
    /// The four triangles osu!'s <c>Triangles</c> puts on a 64x32 badge, frozen: their apex relative to the badge,
    /// their side in units and their shade from dark to light. Each grade always gets the same ones.
    /// </summary>
    private static IEnumerable<(PointF Apex, float Side, float Shade)> Triangles(string rank)
    {
        // AimCount = 64 * 32 * 0.002 = 4.
        var random = new Random(rank.Aggregate(17, (seed, character) => seed * 31 + character));
        for (var i = 0; i < 4; i++)
        {
            double u1 = 1 - random.NextDouble(), u2 = 1 - random.NextDouble();
            double normal = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
            float scale = Math.Max((float)(0.5 + 0.16 * normal), 0.1f);
            float maxOffset = 100 * scale * 0.866f / 32;
            float y = (float)(-maxOffset + (1 + maxOffset) * random.NextDouble());
            float x = (float)random.NextDouble();
            yield return (new PointF(x, y), 100 * scale, (float)random.NextDouble());
        }
    }

    /// <summary>The badge's colour (<c>OsuColour.ForRank</c>) and the top and bottom of its letters' gradient.</summary>
    private static (Rgba32 Fill, Rgba32 Top, Rgba32 Bottom) RankColors(string rank)
    {
        static Rgba32 Hex(string hex) => Color.ParseHex(hex).ToPixel<Rgba32>();
        return rank switch
        {
            "XH" => (Hex("de31ae"), Hex("ffffff"), Hex("afdff0")),
            "X" => (Hex("de31ae"), Hex("ffe7a8"), Hex("ffb800")),
            "SH" => (Hex("02b5c3"), Hex("ffffff"), Hex("afdff0")),
            "S" => (Hex("02b5c3"), Hex("ffe7a8"), Hex("ffb800")),
            "A" => (Hex("88da20"), Hex("275227"), Hex("275227")),
            "B" => (Hex("e3b130"), Hex("553a2b"), Hex("553a2b")),
            "C" => (Hex("ff8e5d"), Hex("473625"), Hex("473625")),
            "D" => (Hex("ff5a5a"), Hex("512525"), Hex("512525")),
            _ => (Hex("3f3f3f"), Hex("cc3333"), Hex("cc3333"))
        };
    }

    // A pill of text (the status, the stars): Torus Bold this part of the height, with this much padding at each end.
    private const float PillTextSize = 0.62f, PillPadding = 0.5f, StarPillStar = 0.56f, StarPillGap = 0.16f;

    /// <summary>The width of a beatmap's status pill <paramref name="height" /> pixels high.</summary>
    public static float StatusWidth(string? status, float height) =>
        TorusBold.Value.Width(StatusName(status), PillTextSize * height) + 2 * PillPadding * height;

    /// <summary>
    /// The status of a beatmap (ranked, loved … graveyard, as the osu! API writes it) as osu!'s
    /// <c>BeatmapSetOnlineStatusPill</c>: upper case on the colour of <c>OsuColour.ForBeatmapSetOnlineStatus</c>.
    /// </summary>
    public static void DrawStatus(IImageProcessingContext context, string? status, float x, float y, float height)
    {
        (Rgba32 fill, Rgba32 text) = StatusColors(status);
        using Image<Rgba32> pill = RenderPill(StatusWidth(status, height), height, fill);
        DrawCentred(pill, TorusBold.Value, StatusName(status), PillTextSize * height, 0, pill.Width / 2f,
            pill.Height / 2f, _ => text);
        context.DrawImage(pill, new Point((int)MathF.Round(x), (int)MathF.Round(y)), 1);
    }

    /// <summary>The width of a star rating pill <paramref name="height" /> pixels high.</summary>
    public static float StarsWidth(double stars, float height) =>
        (2 * PillPadding + StarPillStar + StarPillGap) * height +
        TorusBold.Value.Width(ScoreFormat.Stars(stars), PillTextSize * height);

    /// <summary>
    /// A star rating as osu!'s <c>StarRatingDisplay</c>: a star and the rating on the colour of the website's
    /// spectrum, the text dark up to 6.5★ and yellow above.
    /// </summary>
    public static void DrawStars(IImageProcessingContext context, double stars, float x, float y, float height)
    {
        (Color fill, Color text) = CardDrawing.StarRatingColors(stars);
        Rgba32 textColor = text.ToPixel<Rgba32>();
        using Image<Rgba32> pill = RenderPill(StarsWidth(stars, height), height, fill.ToPixel<Rgba32>());
        float starRadius = StarPillStar * height / 2, left = PillPadding * height;
        pill.Mutate(image => image.Fill(text, CardDrawing.Star(
            new PointF(left + starRadius, pill.Height / 2f), starRadius)));
        string value = ScoreFormat.Stars(stars);
        float textLeft = left + 2 * starRadius + StarPillGap * height;
        BitmapFont font = TorusBold.Value;
        float size = PillTextSize * height;
        DrawCentred(pill, font, value, size, 0, textLeft + font.Width(value, size) / 2, pill.Height / 2f,
            _ => textColor);
        context.DrawImage(pill, new Point((int)MathF.Round(x), (int)MathF.Round(y)), 1);
    }

    private static Image<Rgba32> RenderPill(float width, float height, Rgba32 fill)
    {
        int pixelsWide = Math.Max(2, (int)MathF.Ceiling(width)), pixelsHigh = Math.Max(2, (int)MathF.Round(height));
        var pill = new Image<Rgba32>(pixelsWide, pixelsHigh);
        pill.Mutate(image => image.Fill(fill, CardDrawing.RoundedRectangle(0, 0, pixelsWide, pixelsHigh, pixelsHigh / 2f)));
        return pill;
    }

    private static string StatusName(string? status) => status?.Trim().ToLowerInvariant() switch
    {
        "ranked" => "RANKED",
        "approved" => "APPROVED",
        "qualified" => "QUALIFIED",
        "loved" => "LOVED",
        "pending" => "PENDING",
        "wip" => "WIP",
        "graveyard" => "GRAVEYARD",
        _ => "UNKNOWN"
    };

    /// <summary>The pill's colour and its text's: dark text, except grey on the black of the graveyard.</summary>
    private static (Rgba32 Fill, Rgba32 Text) StatusColors(string? status)
    {
        static Rgba32 Hex(string hex) => Color.ParseHex(hex).ToPixel<Rgba32>();
        return status?.Trim().ToLowerInvariant() switch
        {
            "ranked" or "approved" => (Hex("b3ff66"), Hex("222222")),
            "qualified" => (Hex("66ccff"), Hex("222222")),
            "loved" => (Hex("ff66aa"), Hex("222222")),
            "pending" or "wip" => (Hex("ffd966"), Hex("222222")),
            _ => (Hex("000000"), Hex("9ebab8"))
        };
    }

    /// <summary>Text centred on its ink both ways around (<paramref name="centerX" />, <paramref name="centerY" />).</summary>
    private static void DrawCentred(Image<Rgba32> target, BitmapFont font, string text, float size, float spacing,
        float centerX, float centerY, Func<float, Rgba32> color)
    {
        (float inkTop, float inkBottom) = font.InkBounds(text, size);
        font.Draw(target, text, centerX - font.Width(text, size, spacing) / 2, centerY - (inkTop + inkBottom) / 2,
            size, color, spacing);
    }

    /// <summary>A white texture multiplied by a colour, as osu! colours a sprite, stretched over a box.</summary>
    private static void DrawTinted(Image<Rgba32> target, Image<Rgba32> texture, Rgba32 tint, float x, float y,
        float width, float height)
    {
        using Image<Rgba32> sized = texture.Clone(image => image.Resize(Math.Max(1, (int)MathF.Round(width)),
            Math.Max(1, (int)MathF.Round(height))));
        sized.ProcessPixelRows(rows =>
        {
            for (var row = 0; row < rows.Height; row++)
            {
                foreach (ref Rgba32 pixel in rows.GetRowSpan(row))
                    pixel = new Rgba32((byte)(pixel.R * tint.R / 255), (byte)(pixel.G * tint.G / 255),
                        (byte)(pixel.B * tint.B / 255), pixel.A);
            }
        });
        target.Mutate(image => image.DrawImage(sized, new Point((int)MathF.Round(x), (int)MathF.Round(y)), 1));
    }

    /// <summary>A cog of eight teeth: FontAwesome's cog stands there in osu!.</summary>
    private static IPath Cog(PointF center, float radius)
    {
        const int teeth = 8;
        var points = new List<PointF>();
        for (var tooth = 0; tooth < teeth; tooth++)
        {
            double start = tooth * 2 * Math.PI / teeth;
            double step = 2 * Math.PI / teeth;
            foreach ((double part, float r) in new[] { (0.0, 0.72f), (0.12, 1f), (0.38, 1f), (0.5, 0.72f) })
            {
                double angle = start + part * step;
                points.Add(new PointF(center.X + radius * r * (float)Math.Cos(angle),
                    center.Y + radius * r * (float)Math.Sin(angle)));
            }
        }

        return new Polygon(new LinearLineSegment(points.ToArray()));
    }

    /// <summary>RGB multiplied by a factor and capped, as osu!'s <c>Lighten</c>, <c>Darken</c> and <c>Multiply</c> do.</summary>
    private static Rgba32 Scale(Rgba32 color, float factor) => new(
        (byte)Math.Min(255, color.R * factor), (byte)Math.Min(255, color.G * factor),
        (byte)Math.Min(255, color.B * factor), color.A);

    private static Rgba32 Mix(Rgba32 from, Rgba32 to, float t) => new(
        (byte)(from.R + (to.R - from.R) * t), (byte)(from.G + (to.G - from.G) * t),
        (byte)(from.B + (to.B - from.B) * t), (byte)(from.A + (to.A - from.A) * t));
}
