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
/// pp, with the beatmap's star rating and status left of the pp. The colours are the website's (its default pink
/// theme); a row may have its beatmap's cover behind it. The picture is always the same size: the rows share it, and
/// shrink when there are many.
/// </summary>
public sealed class ScoreListCardGenerator
{
    // Everything below is in units of which the picture is 720 high (1.5 pixels each). The width follows from the
    // columns: the picture is as high as the card of one score, and as wide as its columns need.

    // The column of the star rating over the status, between the side text and the pp panel. The heights are those
    // of the pills in a row of full size (a smaller row shrinks them with everything else); a pill wider than the
    // column is lowered until it fits, so a larger height needs a wider column. The picture grows with the column.
    private const int InfoWidth = 150;
    private const float StarsHeight = 40, StatusHeight = 35;
    private const float InfoX = 1098;

    private const int Margin = 24, HeaderHeight = 88, RowGap = 6, MaximumRowHeight = 150;
    private const float PpPanelX = InfoX + InfoWidth + 12, PpPanelWidth = 160;

    // Even, so that the covers behind the rows are whole pixels wide.
    private const int UnitWidth = ((int)(PpPanelX + PpPanelWidth) + Margin + 1) / 2 * 2, UnitHeight = 720;

    /// <summary>The size of the picture: as high as the card of one score.</summary>
    public const int Height = ScoreCardGenerator.Height, Width = UnitWidth * Height / UnitHeight;

    private const float Scale = (float)Height / UnitHeight;

    /// <summary>The row height from which a row's contents have their full size.</summary>
    private const float FullSizeRowHeight = 80;

    private const float Right = UnitWidth - Margin, ArrowWidth = 20, RowRadius = 20;
    private const float BadgeX = 40, BadgeWidth = 88, BadgeHeight = 44;
    private const float TextX = 146, ModsRight = 808, AccuracyX = 830, SideX = 964;
    private const float ModHeight = 46, ModsMaximumWidth = 330;

    /// <summary>How far the grade and the beatmap move right when the rows have numbers («#200» at most).</summary>
    private const float NumberColumn = 72;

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
        Font sideFont = Fit(row.Side, _extraBold, 28 * size, 13, InfoX - SideX - 8);
        DrawText(context, row.Side, sideFont, Color.White, SideX, upper, VerticalAlignment.Center);
        DrawText(context, row.Detail, Fit(row.Detail, _bold, 23 * size, 13, InfoX - AccuracyX - 8), Color.White,
            AccuracyX, lower, VerticalAlignment.Center);
        DrawBeatmapInfo(context, row, upper, lower, size);
        DrawPp(context, row, center, upper, lower, size);
    }

    /// <summary>The star rating over the status, as osu!lazer draws them, in the middle of their column.</summary>
    private static void DrawBeatmapInfo(IImageProcessingContext context, ScoreListRow row, float upper, float lower,
        float size)
    {
        const float center = InfoX + InfoWidth / 2;
        if (row.StarRating is { } stars && double.IsFinite(stars))
        {
            float height = FitHeight(StarsHeight * size, pixels => LazerIcons.StarsWidth(stars, pixels));
            float width = LazerIcons.StarsWidth(stars, height * Scale) / Scale;
            LazerIcons.DrawStars(context, stars, (center - width / 2) * Scale, (upper - height / 2) * Scale,
                height * Scale);
        }

        if (row.Status is { Length: > 0 } status)
        {
            float height = FitHeight(StatusHeight * size, pixels => LazerIcons.StatusWidth(status, pixels));
            float width = LazerIcons.StatusWidth(status, height * Scale) / Scale;
            LazerIcons.DrawStatus(context, status, (center - width / 2) * Scale, (lower - height / 2) * Scale,
                height * Scale);
        }

        // A pill wider than the column is made lower until it fits; its width grows with its height.
        static float FitHeight(float height, Func<float, float> widthInPixels)
        {
            float width = widthInPixels(height * Scale) / Scale;
            return width > InfoWidth ? height * InfoWidth / width : height;
        }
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

        static float Gap(float modHeight) => modHeight * 0.02f;
    }

    private static float ModWidth(ModBadge mod, float height) => LazerIcons.ModWidth(mod, height);

    /// <summary>A mod as osu!lazer draws it; images ignore the drawing transform, so it is placed in pixels.</summary>
    private static void DrawMod(IImageProcessingContext context, ModBadge mod, float x, float y, float height) =>
        LazerIcons.DrawMod(context, mod, x * Scale, y * Scale, height * Scale);

    /// <summary>The grade as osu!lazer draws it (<see cref="LazerIcons" />), smaller in a low row.</summary>
    private static void DrawRankBadge(IImageProcessingContext context, string rank, float x, float center, float size)
    {
        float width = BadgeWidth * size, height = BadgeHeight * size;
        // The badge keeps its place in the column when it is smaller.
        x += (BadgeWidth - width) / 2;
        LazerIcons.DrawRank(context, rank, x * Scale, (center - height / 2) * Scale, height * Scale);
    }

    private static int Pixels(float units) => (int)MathF.Round(units * Scale);

    /// <summary>Where a smaller text is centred to stand on the line of a larger one centred at <paramref name="center" />.</summary>
    private static float OnBaselineOf(float center, float size, float smallerSize) => center + (size - smallerSize) * 0.35f;
}
