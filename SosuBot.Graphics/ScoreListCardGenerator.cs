using System.Numerics;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SosuBot.Graphics.Models;
using static SosuBot.Graphics.CardDrawing;
using static SosuBot.Graphics.ScoreFormat;

namespace SosuBot.Graphics;

/// <summary>
/// Draws a list of scores the way a profile on osu.ppy.sh lists best performance: grade, beatmap, mods, accuracy and
/// pp. The colours are the website's (its default pink theme); a row may have its beatmap's cover behind it. The
/// picture is always the same size: the rows share it, and shrink when there are many.
/// </summary>
public sealed class ScoreListCardGenerator
{
    /// <summary>The size of the picture, the same as of the card of one score.</summary>
    public const int Width = ScoreCardGenerator.Width, Height = ScoreCardGenerator.Height;

    // Everything below is in units of which the picture is 1280 x 720.
    private const int UnitWidth = 1280, UnitHeight = 720;
    private const float Scale = (float)Width / UnitWidth;
    private const int Margin = 24, HeaderHeight = 88, RowGap = 6, MaximumRowHeight = 150;

    /// <summary>The row height from which a row's contents have their full size.</summary>
    private const float FullSizeRowHeight = 80;

    private const float Right = UnitWidth - Margin, PpPanelX = 1092, ArrowWidth = 20, RowRadius = 20;
    private const float BadgeX = 40, BadgeWidth = 88, BadgeHeight = 44;
    private const float TextX = 146, ModsRight = 808, AccuracyX = 830, SideX = 964;
    private const float ModHeight = 46, ModsMaximumWidth = 330;

    /// <summary>How far the grade and the beatmap move right when the rows have numbers («#200» at most).</summary>
    private const float NumberColumn = 72;

    /// <summary>Width of a mod icon by its height.</summary>
    private const float ModAspect = 1.42f;

    private static readonly Color Background = Color.ParseHex("382E32");
    private static readonly Color RowFill = Color.ParseHex("54454C");
    private static readonly Color PpPanelFill = Color.ParseHex("46393F");
    private static readonly Color Pink = Color.ParseHex("FF66AB");
    private static readonly Color PpUnit = Color.ParseHex("C27095");
    private static readonly Color Muted = Color.ParseHex("A38F98");
    private static readonly Color Yellow = Color.ParseHex("FFCC22");
    private static readonly Color DarkYellow = Color.ParseHex("EEAA00");

    private readonly FontFamily _bold = CardFonts.Shared.Bold;
    private readonly FontFamily _extraBold = CardFonts.Shared.ExtraBold;

    /// <summary>The picture as PNG.</summary>
    public MemoryStream Generate(ScoreListCardData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        using Image<Rgba32> card = new(Width, Height);
        card.Mutate(context =>
        {
            context.Fill(Background);
            context.SetDrawingTransform(Matrix3x2.CreateScale(Scale));
            DrawHeader(context, data);

            // Few rows stay in the middle. Even numbers of units are whole pixels, which the covers need.
            const int available = UnitHeight - HeaderHeight - Margin;
            int count = Math.Max(data.Rows.Count, 1);
            int rowHeight = Math.Min((available + RowGap) / count - RowGap, MaximumRowHeight) / 2 * 2;
            int top = HeaderHeight + (available - count * (rowHeight + RowGap) + RowGap) / 4 * 2;
            float indent = data.Rows.Any(row => row.Number is not null) ? NumberColumn : 0;
            for (var i = 0; i < data.Rows.Count; i++)
                DrawRow(context, data.Rows[i], top + i * (rowHeight + RowGap), rowHeight, indent);
        });

        MemoryStream output = new();
        card.Save(output, new PngEncoder());
        output.Position = 0;
        return output;
    }

    private void DrawHeader(IImageProcessingContext context, ScoreListCardData data)
    {
        const float center = HeaderHeight / 2f;
        context.Fill(Pink, RoundedRectangle(Margin, center - 17, 6, 34, 3));
        float x = Margin + 22;
        x += DrawText(context, data.Title, _extraBold.CreateFont(36), Color.White, x, center, VerticalAlignment.Center) + 20;
        if (data.Count is not { } count)
            return;

        Font font = _extraBold.CreateFont(26);
        string text = Number(count, "0");
        float width = Measure(text, font).Width + 44;
        context.Fill(Color.Black.WithAlpha(0.45f), RoundedRectangle(x, center - 20, width, 40, 20));
        DrawText(context, text, font, Muted, x + 22, center, VerticalAlignment.Center);
    }

    private void DrawRow(IImageProcessingContext context, ScoreListRow row, int y, int height, float indent)
    {
        DrawRowBackground(context, row, y, height);

        float size = Math.Min(height / FullSizeRowHeight, 1);
        float center = y + height / 2f, upper = center - 18 * size, lower = center + 22 * size;
        // A smaller badge stays in the middle of its column; the number keeps close to it.
        DrawNumber(context, row, BadgeX + indent + BadgeWidth * (1 - size) / 2 - 12 * size, center, size);
        DrawRankBadge(context, row.Rank, BadgeX + indent, center, size);
        float modsLeft = DrawMods(context, row.Mods, center, ModHeight * size);
        DrawBeatmap(context, row, TextX + indent, upper, lower, modsLeft - 18 - TextX - indent, size);

        Font statFont = _extraBold.CreateFont(28 * size);
        DrawText(context, $"{Accuracy(row.AccuracyPercent)}%", statFont, Yellow, AccuracyX, upper, VerticalAlignment.Center);
        Font sideFont = Fit(row.Side, _extraBold, 28 * size, 13, PpPanelX - SideX - 8);
        DrawText(context, row.Side, sideFont, Color.White, SideX, upper, VerticalAlignment.Center);
        DrawText(context, row.Detail, Fit(row.Detail, _bold, 23 * size, 13, PpPanelX - AccuracyX - 8), Color.White,
            AccuracyX, lower, VerticalAlignment.Center);
        DrawPp(context, row, center, upper, lower, size);
    }

    /// <summary>«#1», ending at <paramref name="right" />, left of the grade.</summary>
    private void DrawNumber(IImageProcessingContext context, ScoreListRow row, float right, float center, float size)
    {
        if (row.Number is not { } number)
            return;

        string text = $"#{number}";
        Font font = Fit(text, _extraBold, 26 * size, 12, right - BadgeX);
        DrawText(context, text, font, row.Background is null ? Muted : SoftText, right - Measure(text, font).Width,
            center, VerticalAlignment.Center);
    }

    private void DrawPp(IImageProcessingContext context, ScoreListRow row, float center, float upper, float lower,
        float size)
    {
        bool hasFullCombo = row.FullComboPp is { } fullCombo && double.IsFinite(fullCombo);
        string pp = WholePp(row.Pp), unit = row.Pp is { } value && double.IsFinite(value) ? "pp" : "";
        Font ppFont = _extraBold.CreateFont(36 * size), unitFont = _extraBold.CreateFont(25 * size);
        float ppWidth = Measure(pp, ppFont).Width, unitWidth = unit.Length == 0 ? 0 : Measure(unit, unitFont).Width;
        const float panelCenter = (PpPanelX + ArrowWidth + Right) / 2 - 2;
        float x = panelCenter - (ppWidth + unitWidth) / 2, y = hasFullCombo ? upper : center;
        DrawText(context, pp, ppFont, Pink, x, y, VerticalAlignment.Center);
        DrawText(context, unit, unitFont, PpUnit, x + ppWidth, OnBaselineOf(y, 36 * size, 25 * size), VerticalAlignment.Center);
        if (!hasFullCombo)
            return;

        string text = $"FC {WholePp(row.FullComboPp)}pp";
        Font font = _bold.CreateFont(20 * size);
        DrawText(context, text, font, SoftText, panelCenter - Measure(text, font).Width / 2, lower, VerticalAlignment.Center);
    }

    /// <summary>The row's two parts: the main one, which points into the pp panel at the right end.</summary>
    private static void DrawRowBackground(IImageProcessingContext context, ScoreListRow row, int y, int height)
    {
        using Image<Rgba32>? cover = TryLoad(row.Background);
        if (cover is not null)
        {
            DrawCover(context, cover, y, height);
            return;
        }

        // The pp panel is the row's own rounded end; the main part covers the rest.
        context.Fill(PpPanelFill, RoundedRectangle(Margin, y, Right - Margin, height, RowRadius));
        context.Fill(RowFill, RoundedRectangle(Margin, y, RowRadius * 4, height, RowRadius));
        context.Fill(RowFill, new Polygon(new LinearLineSegment(
            new PointF(Margin + RowRadius * 2, y), new PointF(PpPanelX, y),
            new PointF(PpPanelX + ArrowWidth, y + height / 2f), new PointF(PpPanelX, y + height),
            new PointF(Margin + RowRadius * 2, y + height))));
    }

    /// <summary>The beatmap's cover over the whole row, darkened for the text, with the pp panel darker still.</summary>
    private static void DrawCover(IImageProcessingContext context, Image<Rgba32> cover, int y, int height)
    {
        const int width = UnitWidth - 2 * Margin;
        // Images ignore the drawing transform.
        cover.Mutate(image => image.Resize(new ResizeOptions
        {
            Size = new Size(Pixels(width), Pixels(height)),
            Mode = ResizeMode.Crop,
            Position = AnchorPositionMode.Center
        }));
        context.DrawImage(cover, new Point(Pixels(Margin), Pixels(y)), 1);

        var row = new RectangularPolygon(Margin, y, width, height);
        context.Fill(Color.Black.WithAlpha(0.68f), row);
        context.Fill(Color.Black.WithAlpha(0.4f), new Polygon(new LinearLineSegment(
            new PointF(PpPanelX, y), new PointF(Right, y), new PointF(Right, y + height),
            new PointF(PpPanelX, y + height), new PointF(PpPanelX + ArrowWidth, y + height / 2f))));
        // The corners are cut by painting the picture's background over them.
        context.Fill(Background, row.Clip(RoundedRectangle(Margin, y, width, height, RowRadius)));
    }

    /// <summary>«Title by Artist» over «Difficulty  when»: the artist and the difficulty are cut first.</summary>
    private void DrawBeatmap(IImageProcessingContext context, ScoreListRow row, float left, float upper, float lower,
        float width, float size)
    {
        Font titleFont = _extraBold.CreateFont(25 * size), artistFont = _bold.CreateFont(20 * size);
        string title = Ellipsize(row.Title, titleFont, width);
        float titleWidth = DrawText(context, title, titleFont, Color.White, left, upper, VerticalAlignment.Center) + 9;
        if (width - titleWidth > 70)
        {
            DrawText(context, Ellipsize(row.Artist, artistFont, width - titleWidth), artistFont, Color.White,
                left + titleWidth, OnBaselineOf(upper, 25 * size, 20 * size), VerticalAlignment.Center);
        }

        const float gap = 22;
        Font font = _bold.CreateFont(23 * size);
        float whenWidth = Measure(row.When, font).Width;
        string difficulty = Ellipsize(row.Difficulty, font, Math.Max(width - whenWidth - gap, 60));
        float difficultyWidth = DrawText(context, difficulty, font, DarkYellow, left, lower, VerticalAlignment.Center);
        DrawText(context, row.When, font, row.Background is null ? Muted : SoftText, left + difficultyWidth + gap, lower, VerticalAlignment.Center);
    }

    /// <summary>The mods, ending at <see cref="ModsRight" />; returns where they start.</summary>
    private float DrawMods(IImageProcessingContext context, IReadOnlyList<ModBadge> mods, float center, float height)
    {
        if (mods.Count == 0)
            return ModsRight;

        float total = TotalWidth(height);
        if (total > ModsMaximumWidth)
        {
            height *= ModsMaximumWidth / total;
            total = TotalWidth(height);
        }

        float left = ModsRight - total, x = left;
        foreach (ModBadge mod in mods)
        {
            DrawMod(context, mod, x, center - height / 2, height);
            x += ModWidth(mod, height) + Gap(height);
        }

        return left;

        float TotalWidth(float modHeight) => mods.Sum(mod => ModWidth(mod, modHeight)) + Gap(modHeight) * (mods.Count - 1);

        static float Gap(float modHeight) => modHeight * 0.08f;
    }

    private Font ExtraFont(float height) => _extraBold.CreateFont(height * 0.5f);

    private float ModWidth(ModBadge mod, float height) => height * ModAspect +
        (mod.Extra.Length == 0 ? 0 : Measure(mod.Extra, ExtraFont(height)).Width + height * 0.4f);

    private void DrawMod(IImageProcessingContext context, ModBadge mod, float x, float y, float height)
    {
        Color color = Color.ParseHex(mod.Color);
        float width = height * ModAspect, side = width * 0.24f;
        if (mod.Extra.Length > 0)
        {
            float start = x + width / 2, end = x + ModWidth(mod, height);
            context.Fill(Darken(color, 3.8f), RoundedPolygon(height * 0.14f,
                new PointF(start, y), new PointF(end - side, y), new PointF(end, y + height / 2),
                new PointF(end - side, y + height), new PointF(start, y + height)));
            DrawText(context, mod.Extra, ExtraFont(height), color, x + width + height * 0.06f, y + height / 2,
                VerticalAlignment.Center);
        }

        context.Fill(color, RoundedPolygon(height * 0.14f,
            new PointF(x + side, y), new PointF(x + width - side, y), new PointF(x + width, y + height / 2),
            new PointF(x + width - side, y + height), new PointF(x + side, y + height), new PointF(x, y + height / 2)));

        Color glyphColor = Darken(color, 4.5f);
        using Image<Rgba32>? icon = TryLoad(mod.Icon);
        if (icon is null)
        {
            Font font = Fit(mod.Acronym, _extraBold, height * 0.5f, 8, width - side);
            DrawText(context, mod.Acronym, font, glyphColor, x + (width - Measure(mod.Acronym, font).Width) / 2,
                y + height / 2, VerticalAlignment.Center);
            return;
        }

        Rgba32 tint = glyphColor.ToPixel<Rgba32>();
        icon.Mutate(image => image.Resize(new ResizeOptions
        {
            Size = new Size(Math.Max(1, Pixels(width)), Math.Max(1, Pixels(height))),
            Mode = ResizeMode.Max
        }));
        icon.ProcessPixelRows(pixels =>
        {
            for (var row = 0; row < pixels.Height; row++)
            {
                foreach (ref Rgba32 pixel in pixels.GetRowSpan(row))
                    pixel = new Rgba32(tint.R, tint.G, tint.B, pixel.A);
            }
        });
        context.DrawImage(icon, new Point(Pixels(x + width / 2) - icon.Width / 2,
            Pixels(y + height / 2) - icon.Height / 2), 1);
    }

    /// <summary>The grade as the website draws it: a pill with triangles and the letter.</summary>
    private void DrawRankBadge(IImageProcessingContext context, string rank, float x, float center, float size)
    {
        (string fill, string text) = rank.Trim().ToUpperInvariant() switch
        {
            "XH" => ("DE31AE", "E1F3FB"),
            "X" => ("DE31AE", "FFDD55"),
            "SH" => ("02B5C3", "E1F3FB"),
            "S" => ("02B5C3", "FFDD55"),
            "A" => ("88DA20", "275227"),
            "B" => ("E3B130", "553A2B"),
            "C" => ("FF8E5D", "473625"),
            _ => ("FF5A5A", "512525")
        };
        Color background = Color.ParseHex(fill);
        // The badge keeps its place in the column when it is smaller.
        float width = BadgeWidth * size, height = BadgeHeight * size, y = center - height / 2;
        x += (BadgeWidth - width) / 2;
        context.Fill(background, RoundedRectangle(x, y, width, height, height / 2));
        DrawTriangle(14, 10, 24, Darken(background, 1.12f));
        DrawTriangle(30, 22, 18, Lighten(background, 0.12f));
        DrawTriangle(46, 8, 28, Darken(background, 1.18f));
        DrawTriangle(62, 24, 14, Lighten(background, 0.1f));

        string grade = Grade(rank);
        Font font = _extraBold.CreateFont(35 * size);
        float textX = x + (width - Measure(grade, font).Width) / 2, textY = center;
        DrawText(context, grade, font, Color.Black.WithAlpha(0.25f), textX, textY + 2, VerticalAlignment.Center);
        DrawText(context, grade, font, Color.ParseHex(text), textX, textY, VerticalAlignment.Center);

        void DrawTriangle(float left, float top, float side, Color color) => context.Fill(color, new Polygon(
            new LinearLineSegment(At(left + side / 2, top), At(left + side, top + side * 0.866f),
                At(left, top + side * 0.866f))));

        PointF At(float left, float top) => new(x + left * size, y + top * size);
    }

    private static int Pixels(float units) => (int)MathF.Round(units * Scale);

    /// <summary>Where a smaller text is centred to stand on the line of a larger one centred at <paramref name="center" />.</summary>
    private static float OnBaselineOf(float center, float size, float smallerSize) => center + (size - smallerSize) * 0.35f;

    private static Color Darken(Color color, float factor)
    {
        Rgba32 pixel = color.ToPixel<Rgba32>();
        return Color.FromRgb((byte)(pixel.R / factor), (byte)(pixel.G / factor), (byte)(pixel.B / factor));
    }

    /// <summary>A polygon whose corners are rounded.</summary>
    private static IPath RoundedPolygon(float radius, params PointF[] points)
    {
        var builder = new PathBuilder();
        PointF? last = null;
        for (var i = 0; i < points.Length; i++)
        {
            PointF corner = points[i];
            PointF before = Towards(corner, points[(i + points.Length - 1) % points.Length]);
            PointF after = Towards(corner, points[(i + 1) % points.Length]);
            if (last is { } from)
                builder.AddLine(from, before);
            builder.AddQuadraticBezier(before, corner, after);
            last = after;
        }

        return builder.CloseAllFigures().Build();

        PointF Towards(PointF from, PointF to)
        {
            float length = MathF.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
            float part = Math.Min(radius / length, 0.5f);
            return new PointF(from.X + (to.X - from.X) * part, from.Y + (to.Y - from.Y) * part);
        }
    }
}
