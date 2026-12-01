using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using static SosuBot.Graphics.CardDrawing;
using static SosuBot.Graphics.ScoreFormat;

namespace SosuBot.Graphics;

/// <summary>
/// The picture of the /start question about answering with text or pictures: an example of each side by side, each
/// under its label. A message with buttons can hold only one picture, so the two examples become one.
/// </summary>
public sealed class ReplyStyleExamplesGenerator
{
    public const int Width = 1600;
    public const int Height = 1000;
    private const int Margin = 48, Gap = 48, LabelHeight = 110;

    private readonly FontFamily _extraBold = CardFonts.Shared.ExtraBold;

    /// <summary>The picture as JPEG. A missing or broken example leaves an empty frame in its place.</summary>
    public MemoryStream Generate(byte[]? textExample, byte[]? picturesExample, string textLabel, string picturesLabel)
    {
        using Image<Rgba32> canvas = new(Width, Height);
        using Image<Rgba32>? text = TryLoad(textExample);
        using Image<Rgba32>? pictures = TryLoad(picturesExample);

        const float columnWidth = (Width - 2 * Margin - Gap) / 2f;
        canvas.Mutate(context =>
        {
            context.Fill(new LinearGradientBrush(new PointF(0, 0), new PointF(Width, Height),
                GradientRepetitionMode.None, new ColorStop(0, Color.ParseHex("23343D")),
                new ColorStop(1, Color.ParseHex("121C22"))));
            DrawColumn(context, Margin, columnWidth, textLabel, text);
            DrawColumn(context, Margin + columnWidth + Gap, columnWidth, picturesLabel, pictures);
        });

        MemoryStream output = new();
        canvas.SaveAsJpeg(output, new JpegEncoder { Quality = 90 });
        output.Position = 0;
        return output;
    }

    private void DrawColumn(IImageProcessingContext context, float x, float width, string label, Image<Rgba32>? example)
    {
        Font font = Fit(label, _extraBold, 56, 28, width);
        DrawText(context, label, font, Color.White, x + (width - Measure(label, font).Width) / 2, Margin + LabelHeight / 2f,
            VerticalAlignment.Center);

        float top = Margin + LabelHeight, height = Height - top - Margin;
        context.Fill(Color.Black.WithAlpha(0.25f), RoundedRectangle(x, top, width, height, 28));
        if (example is null)
        {
            context.Draw(Color.White.WithAlpha(0.35f), 4, RoundedRectangle(x + 2, top + 2, width - 4, height - 4, 26));
            return;
        }

        // The whole example, as large as fits the frame.
        example.Mutate(image => image.Resize(new ResizeOptions
        {
            Size = new Size((int)width - 32, (int)height - 32),
            Mode = ResizeMode.Max
        }));
        context.DrawImage(example, new Point((int)(x + (width - example.Width) / 2), (int)(top + (height - example.Height) / 2)), 1);
    }
}
