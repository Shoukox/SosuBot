using System.Globalization;
using System.Numerics;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SosuBot.Graphics.Models;
using static SosuBot.Graphics.CardDrawing;
using static SosuBot.Graphics.ScoreFormat;

namespace SosuBot.Graphics;

/// <summary>
/// Draws the /scorep picture: the beatmap's background with the score's statistics over its lower part, and the
/// beatmap's title, difficulty, star rating and status (with the completion of a failed score) along the top.
/// The picture is always the same size; a background of another shape is cropped to it.
/// </summary>
public sealed class ScoreCardGenerator
{
    public const int Width = 1920, Height = 1080;

    // The block of statistics in the units of ScoreStatsPainter.
    private const float BlockHeight = 408;
    private const float GradeRowY = 40, ScoreY = 88, HitsRowY = 202, PpRowY = 294;

    // The header: the title and the difficulty on the left; on the right the stars, the status under them and the
    // completion of a failed score under that.
    private const float Margin = 56, HeaderShadeHeight = 290, FirstLineY = 88, SecondLineY = 154, ThirdLineY = 214;

    // The colour of the score's pp: nothing else on the card is gold.
    private static readonly Color PpGold = Color.ParseHex("FFD34E");

    private readonly FontFamily _bold = CardFonts.Shared.Bold;
    private readonly FontFamily _extraBold = CardFonts.Shared.ExtraBold;

    /// <summary>The picture as JPEG: a photo at this size would be several times larger as PNG.</summary>
    public MemoryStream Generate(ScoreCardData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        using Image<Rgba32> card = LoadBackground(data.Background);
        float scale = Math.Min(card.Width / ScoreStatsPainter.Width, card.Height / BlockHeight);
        float blockHeight = BlockHeight * scale;
        // The block is centred horizontally and rests on the bottom edge.
        Matrix3x2 transform = Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(
            (card.Width - ScoreStatsPainter.Width * scale) / 2, card.Height - blockHeight);

        card.Mutate(context =>
        {
            DrawShade(context, card.Width, card.Height, blockHeight);
            DrawHeader(context, data);
            context.SetDrawingTransform(transform);
            DrawGradeRow(context, data, transform, scale);
            DrawStatistics(context, data, new ScoreStatsPainter(card.Width, card.Height, transform));
        });

        MemoryStream output = new();
        card.SaveAsJpeg(output, new JpegEncoder { Quality = 92 });
        output.Position = 0;
        return output;
    }

    private static Image<Rgba32> LoadBackground(byte[]? bytes)
    {
        Image<Rgba32>? background = TryLoad(bytes);
        if (background is null)
        {
            var gradient = new Image<Rgba32>(Width, Height);
            gradient.Mutate(context => context.Fill(new LinearGradientBrush(new PointF(0, 0),
                new PointF(Width, Height), GradientRepetitionMode.None,
                new ColorStop(0, Color.ParseHex("2B4552")), new ColorStop(1, Color.ParseHex("121C22")))));
            return gradient;
        }

        background.Mutate(context => context.Resize(new ResizeOptions
        {
            Size = new Size(Width, Height),
            Mode = ResizeMode.Crop,
            Position = AnchorPositionMode.Center
        }));
        return background;
    }

    /// <summary>Darkens the picture a little, and its lower part enough for the statistics to read on any image.</summary>
    private static void DrawShade(IImageProcessingContext context, int width, int height, float blockHeight)
    {
        context.Fill(Color.Black.WithAlpha(0.22f));
        float top = Math.Max(0, height - blockHeight * 1.35f);
        context.Fill(new LinearGradientBrush(new PointF(0, top), new PointF(0, height - blockHeight * 0.55f),
                GradientRepetitionMode.None, new ColorStop(0, Color.Black.WithAlpha(0)),
                new ColorStop(1, Color.Black.WithAlpha(0.8f))),
            new RectangularPolygon(0, top, width, height - top));
    }

    /// <summary>
    /// The beatmap's title over the difficulty in the top left corner, and in the top right the star rating over the
    /// beatmap's status and the completion of a failed score. The title gives way to the badges: it shrinks first, then
    /// is cut with "…".
    /// </summary>
    private void DrawHeader(IImageProcessingContext context, ScoreCardData data)
    {
        context.Fill(new LinearGradientBrush(new PointF(0, 0), new PointF(0, HeaderShadeHeight),
                GradientRepetitionMode.None, new ColorStop(0, Color.Black.WithAlpha(0.6f)),
                new ColorStop(1, Color.Black.WithAlpha(0))),
            new RectangularPolygon(0, 0, Width, HeaderShadeHeight));

        // Each badge takes the next line; the title and the difficulty give way to the badge on their own line.
        float[] lines = [FirstLineY, SecondLineY, ThirdLineY];
        float[] rightEnds = [Width - Margin, Width - Margin, Width - Margin];
        var line = 0;
        if (data.StarRating is { } stars && double.IsFinite(stars))
        {
            const float height = 66;
            float width = LazerIcons.StarsWidth(stars, height);
            LazerIcons.DrawStars(context, stars, Width - Margin - width, lines[line] - height / 2, height);
            rightEnds[line++] = Width - Margin - width;
        }

        if (data.Status is { Length: > 0 } status)
        {
            const float height = 48;
            float width = LazerIcons.StatusWidth(status, height);
            LazerIcons.DrawStatus(context, status, Width - Margin - width, lines[line] - height / 2, height);
            rightEnds[line++] = Width - Margin - width;
        }

        if (data.CompletionPercent is { } completion && double.IsFinite(completion))
            rightEnds[line] = DrawCompletionBadge(context, completion, lines[line]);

        float titleWidth = rightEnds[0] - 48 - Margin;
        Font titleFont = Fit(data.Title, _extraBold, 64, 44, titleWidth);
        DrawText(context, Ellipsize(data.Title, titleFont, titleWidth), titleFont, Color.White, Margin, FirstLineY,
            VerticalAlignment.Center);
        float versionWidth = rightEnds[1] - 48 - Margin;
        Font versionFont = Fit(data.Version, _bold, 42, 32, versionWidth);
        DrawText(context, Ellipsize(data.Version, versionFont, versionWidth), versionFont, SoftText, Margin, SecondLineY,
            VerticalAlignment.Center);
    }

    /// <summary>«Completed 63.4%», right-aligned on its line; returns its left edge.</summary>
    private float DrawCompletionBadge(IImageProcessingContext context, double completion, float lineY)
    {
        const float height = 54, padding = 22, gap = 12;
        Font labelFont = _bold.CreateFont(28);
        Font valueFont = _extraBold.CreateFont(32);
        const string label = "Completed";
        string value = $"{Number(Math.Clamp(completion, 0, 100), "0.0")}%";
        float labelWidth = Measure(label, labelFont).Width;
        float width = padding + labelWidth + gap + Measure(value, valueFont).Width + padding;
        float x = Width - Margin - width;

        context.Fill(Color.Black.WithAlpha(0.45f), RoundedRectangle(x, lineY - height / 2, width, height, height / 2));
        DrawText(context, label, labelFont, SoftText, x + padding, lineY, VerticalAlignment.Center);
        DrawText(context, value, valueFont, Color.White, x + padding + labelWidth + gap, lineY,
            VerticalAlignment.Center);
        return x;
    }

    private void DrawStatistics(IImageProcessingContext context, ScoreCardData data, ScoreStatsPainter painter)
    {
        painter.DrawScore(context, data.Score, data.MaxScore, ScoreY);
        painter.DrawPillRow(context, HitsRowY,
        [
            ("Accuracy", $"{Accuracy(data.AccuracyPercent)}%"),
            ("Combo", $"{data.Combo}x/{data.MaxCombo}x"),
            .. data.Hits.Select(hit => (hit.Label, hit.Count.ToString(CultureInfo.InvariantCulture)))
        ]);
        DrawPp(context, data);
    }

    /// <summary>
    /// The pp of the score large and gold in the middle of the last row, the first thing players look for, with the
    /// pp of a full combo on its left and of an SS on its right. The large number shrinks when the row would not fit.
    /// </summary>
    private void DrawPp(IImageProcessingContext context, ScoreCardData data)
    {
        const float centerY = PpRowY + 40, sideGap = 44, unitGap = 8;
        const float sideHeight = 56, sidePadding = 22, labelGap = 10;
        Font labelFont = _bold.CreateFont(24), sideFont = _extraBold.CreateFont(30);
        (string Label, string Value, float Width)[] sides =
        [
            Side("FC", Pp(data.FullComboPp)),
            Side("SS", Pp(data.PerfectPp))
        ];

        string value = Pp(data.Pp);
        // A missing value is a dash alone: «— pp» would read as a number.
        string unit = data.Pp is { } pp && double.IsFinite(pp) ? "pp" : "";
        float available = ScoreStatsPainter.Width - 48 - sides.Sum(side => side.Width) - 2 * sideGap;
        float size = 76;
        Font valueFont, unitFont;
        float valueWidth, unitWidth;
        while (true)
        {
            valueFont = _extraBold.CreateFont(size);
            unitFont = _extraBold.CreateFont(size / 2);
            valueWidth = Measure(value, valueFont).Width;
            unitWidth = unit.Length == 0 ? 0 : unitGap + Measure(unit, unitFont).Width;
            if (valueWidth + unitWidth <= available || size <= 40)
                break;
            size -= 2;
        }

        float x = (ScoreStatsPainter.Width - valueWidth - unitWidth) / 2;
        DrawText(context, value, valueFont, unit.Length == 0 ? SoftText : PpGold, x, centerY, VerticalAlignment.Center);
        // The unit sits on the baseline of the number rather than in its middle.
        DrawText(context, unit, unitFont, Lighten(PpGold, 0.3f), x + valueWidth + unitGap, centerY + size * 0.13f,
            VerticalAlignment.Center);

        DrawSide(sides[0], x - sideGap - sides[0].Width);
        DrawSide(sides[1], x + valueWidth + unitWidth + sideGap);

        (string, string, float) Side(string label, string text) => (label, text,
            sidePadding + Measure(label, labelFont).Width + labelGap + Measure(text, sideFont).Width + sidePadding);

        void DrawSide((string Label, string Value, float Width) side, float left)
        {
            context.Fill(PillFill, RoundedRectangle(left, centerY - sideHeight / 2, side.Width, sideHeight, sideHeight / 2));
            float labelWidth = DrawText(context, side.Label, labelFont, SoftText, left + sidePadding, centerY,
                VerticalAlignment.Center);
            DrawText(context, side.Value, sideFont, Color.White, left + sidePadding + labelWidth + labelGap, centerY,
                VerticalAlignment.Center);
        }
    }

    /// <summary>
    /// The icon of the game mode, the grade and the mods as osu!lazer draws them (<see cref="LazerIcons" />), centred
    /// above the score.
    /// </summary>
    private static void DrawGradeRow(IImageProcessingContext context, ScoreCardData data, Matrix3x2 transform, float scale)
    {
        const float gap = 14, modGap = 2, iconSize = 58, rankHeight = 50, modHeight = 56;
        float rankWidth = LazerIcons.RankWidth(rankHeight);

        // As many mods as fit on the row.
        var mods = new List<ModBadge>();
        float total = iconSize + gap + rankWidth + gap;
        foreach (ModBadge mod in data.Mods)
        {
            float width = LazerIcons.ModWidth(mod, modHeight);
            if (total + width > ScoreStatsPainter.Width - 80)
                break;
            mods.Add(mod);
            total += width + modGap;
        }

        total -= mods.Count > 0 ? modGap : gap;
        float x = (ScoreStatsPainter.Width - total) / 2;
        Vector2 iconCenter = Vector2.Transform(new Vector2(x + iconSize / 2, GradeRowY), transform);
        DrawModeIcon(context, data.Mode, new PointF(iconCenter.X, iconCenter.Y), iconSize * scale);
        x += iconSize + gap;

        Vector2 rank = Vector2.Transform(new Vector2(x, GradeRowY - rankHeight / 2), transform);
        LazerIcons.DrawRank(context, data.Rank, rank.X, rank.Y, rankHeight * scale);
        x += rankWidth + gap;
        foreach (ModBadge mod in mods)
        {
            Vector2 at = Vector2.Transform(new Vector2(x, GradeRowY - modHeight / 2), transform);
            LazerIcons.DrawMod(context, mod, at.X, at.Y, modHeight * scale);
            x += LazerIcons.ModWidth(mod, modHeight) + modGap;
        }
    }
}
