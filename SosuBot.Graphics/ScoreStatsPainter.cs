using System.Globalization;
using System.Numerics;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using static SosuBot.Graphics.CardDrawing;
using static SosuBot.Graphics.ScoreFormat;

namespace SosuBot.Graphics;

/// <summary>
/// The score with its progress bar and the rows of statistics, laid out on a block <see cref="Width" /> units wide.
/// <paramref name="transform" /> places that block on the canvas, so the same layout fits a background of any size.
/// </summary>
internal sealed class ScoreStatsPainter(int canvasWidth, int canvasHeight, Matrix3x2 transform)
{
    public const float Width = 1080;
    private const float Margin = 40;

    // Taller than any block: the clipping shapes only have to cover the bar vertically.
    private const float ClipHeight = 10_000;

    private readonly FontFamily _extraBold = CardFonts.Shared.ExtraBold;

    /// <summary>
    /// The score with a progress bar from 0 on the left to the highest standardised score on the right. Where the
    /// bar reaches the digits it wraps around them in a rounded frame and goes on behind them; the progress fills
    /// the frame too. A score above the maximum is a classic one: the bar is full and its ends are not labelled.
    /// </summary>
    public void DrawScore(IImageProcessingContext context, long scoreValue, long? maxScore, float originY)
    {
        Font scoreFont = _extraBold.CreateFont(80);
        string score = scoreValue.ToString("N0", CultureInfo.InvariantCulture);
        var scoreOptions = new RichTextOptions(scoreFont)
        {
            Origin = new PointF((Width - Measure(score, scoreFont).Width) / 2, originY),
            KerningMode = KerningMode.Standard
        };
        FontRectangle digits = TextMeasurer.MeasureBounds(score, scoreOptions);
        float barY = (digits.Top + digits.Bottom) / 2;

        const float thickness = 10;
        bool withinRange = maxScore is > 0 && scoreValue <= maxScore;
        float barStart = Margin, barEnd = Width - Margin;
        if (withinRange)
        {
            Font edgeFont = _extraBold.CreateFont(22);
            string max = maxScore!.Value.ToString("N0", CultureInfo.InvariantCulture);
            barStart += DrawText(context, "0", edgeFont, SoftText, Margin, barY, VerticalAlignment.Center) + 14;
            float maxWidth = Measure(max, edgeFont).Width;
            DrawText(context, max, edgeFont, SoftText, Width - Margin - maxWidth, barY, VerticalAlignment.Center);
            barEnd -= maxWidth + 14;
        }

        // The frame around the digits, with the bar running into its sides.
        float frameHeight = digits.Height + 34;
        float frameLeft = digits.Left - 30, frameRight = digits.Right + 30;
        IPath frame = RoundedRectangle(frameLeft, barY - frameHeight / 2, frameRight - frameLeft, frameHeight,
            frameHeight / 2);
        // The bar's outer ends are round; its inner ends stop square on the middle of the frame's line, so nothing
        // pokes into the frame.
        IPath[] track =
        [
            RoundedRectangle(barStart, barY - thickness / 2, frameLeft - barStart + thickness, thickness, thickness / 2)
                .Clip(new RectangularPolygon(frameLeft, 0, thickness * 2, ClipHeight)),
            frame.GenerateOutline(thickness),
            RoundedRectangle(frameRight - thickness, barY - thickness / 2, barEnd - frameRight + thickness, thickness,
                    thickness / 2)
                .Clip(new RectangularPolygon(frameRight - thickness * 2, 0, thickness * 2, ClipHeight))
        ];

        // Each colour is drawn opaque on its own layer first: the parts merge into one line, and the translucent
        // track does not get brighter where they overlap.
        using Image<Rgba32> trackLayer = new(canvasWidth, canvasHeight);
        trackLayer.Mutate(layer =>
        {
            layer.SetDrawingTransform(transform);
            foreach (IPath part in track)
                layer.Fill(Color.White, part);
        });
        context.DrawImage(trackLayer, new Point(0, 0), 0.16f);

        // The filled part is the track with everything right of the progress cut away.
        float progress = withinRange ? (float)Math.Clamp((double)scoreValue / maxScore!.Value, 0, 1) : 1;
        if (progress > 0)
        {
            float progressX = barStart + (barEnd - barStart) * progress;
            var rest = new RectangularPolygon(progressX, 0, Width - progressX + 1, ClipHeight);
            using Image<Rgba32> filledLayer = new(canvasWidth, canvasHeight);
            filledLayer.Mutate(layer =>
            {
                layer.SetDrawingTransform(transform);
                foreach (IPath part in track)
                    layer.Fill(Accent, progress >= 1 ? part : part.Clip(rest));
            });
            context.DrawImage(filledLayer, new Point(0, 0), 1);
        }

        context.DrawText(scoreOptions, score, Accent);
    }

    // A grade's badge stands as high as the value's digits are.
    private static float RankHeight(float labelSize) => labelSize * 29 / 23 * 1.3f;

    /// <summary>Label pills with the value under each, centred as a row.</summary>
    public void DrawPillRow(IImageProcessingContext context, float y, (string Label, string Value)[] items) =>
        DrawPillRow(context, y, items.Select(item => new Pill(item.Label, item.Value)).ToArray());

    /// <summary>
    /// Label pills with the value under each, centred as a row. A pill with an accent colour stands in a frame of that
    /// colour over a tint of it, its label and value in the colour too.
    /// </summary>
    public void DrawPillRow(IImageProcessingContext context, float y, Pill[] items)
    {
        if (items.Length == 0)
            return;

        const float gap = 14, minimumLabelSize = 15;
        float labelSize = 23, padding = 36;
        Font labelFont, valueFont;
        float[] widths;
        // Mania has the most hit results: shrink the row until it fits the card.
        while (true)
        {
            labelFont = _extraBold.CreateFont(labelSize);
            valueFont = _extraBold.CreateFont(labelSize * 29 / 23);
            Font currentLabelFont = labelFont, currentValueFont = valueFont;
            float currentPadding = padding;
            float rankHeight = RankHeight(labelSize);
            widths = items
                .Select(item => Math.Max(Measure(item.Label, currentLabelFont).Width,
                    item.Rank is null ? Measure(item.Value, currentValueFont).Width : LazerIcons.RankWidth(rankHeight))
                    + currentPadding)
                .ToArray();
            if (widths.Sum() + gap * (items.Length - 1) <= Width - 48 || labelSize <= minimumLabelSize)
                break;

            labelSize -= 1;
            padding = Math.Max(18, padding - 2);
        }

        float x = (Width - widths.Sum() - gap * (items.Length - 1)) / 2;
        for (var i = 0; i < items.Length; i++)
        {
            float center = x + widths[i] / 2;
            Color labelColor = SoftText, valueColor = Color.White;
            if (items[i].Accent is { } accent)
            {
                // The frame takes in the label and the value under it.
                IPath frame = RoundedRectangle(x - 6, y - 6, widths[i] + 12, 92, 24);
                context.Fill(accent.WithAlpha(0.2f), frame);
                context.Draw(accent, 3, frame);
                context.Fill(accent.WithAlpha(0.35f), RoundedRectangle(x, y, widths[i], 38, 19));
                labelColor = Lighten(accent, 0.55f);
                valueColor = Lighten(accent, 0.2f);
            }
            else
            {
                context.Fill(PillFill, RoundedRectangle(x, y, widths[i], 38, 19));
            }

            DrawText(context, items[i].Label, labelFont, labelColor, center - Measure(items[i].Label, labelFont).Width / 2,
                y + 19, VerticalAlignment.Center);
            if (items[i].Rank is { } rank)
            {
                // Images ignore the drawing transform: the badge is placed and sized in pixels.
                float rankHeight = RankHeight(labelSize);
                Vector2 at = Vector2.Transform(new Vector2(center - LazerIcons.RankWidth(rankHeight) / 2,
                    y + 60 - rankHeight / 2), transform);
                LazerIcons.DrawRank(context, rank, at.X, at.Y, rankHeight * transform.M11);
            }
            else
            {
                DrawText(context, items[i].Value, valueFont, valueColor,
                    center - Measure(items[i].Value, valueFont).Width / 2, y + 60, VerticalAlignment.Center);
            }

            x += widths[i] + gap;
        }
    }
}

/// <summary>
/// One label pill of a row and the value under it; an accent colour frames it in that colour. With
/// <paramref name="Rank" /> the value is the badge of that grade as osu!lazer draws it.
/// </summary>
internal readonly record struct Pill(string Label, string Value, Color? Accent = null, string? Rank = null);
