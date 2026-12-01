using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SosuBot.Graphics.Models;
using static SosuBot.Graphics.CardDrawing;
using static SosuBot.Graphics.ScoreFormat;

namespace SosuBot.Graphics;

/// <summary>
/// Draws the card of a beatmap link: the beatmap the way the replay card shows it on top, then a row of pills per
/// scoring system with the pp of each accuracy (<see cref="BeatmapCardData.Presets" />).
/// </summary>
public sealed class BeatmapCardGenerator
{
    public const int Width = ReplayCardGenerator.Width;
    private const float RowHeight = 136, FirstRowY = ReplayCardGenerator.HeaderHeight + 30, BottomMargin = 24;

    private readonly ReplayCardGenerator _header = new();
    private readonly FontFamily _extraBold = CardFonts.Shared.ExtraBold;

    /// <summary>The height of a card with this many rows of presets.</summary>
    public static int HeightFor(int rows) => (int)(FirstRowY + Math.Max(rows, 1) * RowHeight + BottomMargin);

    /// <summary>The card as PNG.</summary>
    public MemoryStream Generate(BeatmapCardData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        using Image<Rgba32> card = new(Width, HeightFor(data.Presets.Count));
        using Image<Rgba32>? cover = TryLoad(data.Background);
        Color tint = cover is null ? ReplayCardGenerator.FallbackTint : ReplayCardGenerator.PanelTint(cover);

        card.Mutate(context =>
        {
            ReplayCardGenerator.DrawBackground(context, cover, tint);
            _header.DrawHeader(context, new ReplayCardData
            {
                Title = data.Title,
                Artist = data.Artist,
                DifficultyName = data.DifficultyName,
                Mapper = data.Mapper,
                Status = data.Status,
                Mode = data.Mode,
                LengthSeconds = data.LengthSeconds,
                MaxCombo = data.MaxCombo,
                Bpm = data.Bpm,
                CircleSize = data.CircleSize,
                ApproachRate = data.ApproachRate,
                Drain = data.Drain,
                OverallDifficulty = data.OverallDifficulty,
                StarRating = data.StarRating,
                Mods = data.Mods
            });
            DrawPresets(context, data.Presets, card.Height);
        });

        MemoryStream output = new();
        card.Save(output, new PngEncoder());
        output.Position = 0;
        return output;
    }

    private void DrawPresets(IImageProcessingContext context, IReadOnlyList<PpPresetRow> rows, int height)
    {
        var painter = new ScoreStatsPainter(Width, height, System.Numerics.Matrix3x2.Identity);
        Font titleFont = _extraBold.CreateFont(24);
        for (var i = 0; i < rows.Count; i++)
        {
            float y = FirstRowY + i * RowHeight;
            string title = rows[i].Title;
            DrawText(context, title, titleFont, SoftText, (Width - Measure(title, titleFont).Width) / 2, y,
                VerticalAlignment.Center);
            painter.DrawPillRow(context, y + 24,
                rows[i].Plays.Select(play => ($"{Accuracy(play.AccuracyPercent)}%", play.Pp is null ? "—" : $"{Pp(play.Pp)}pp"))
                    .ToArray());
        }
    }
}
