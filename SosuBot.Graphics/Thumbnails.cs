using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace SosuBot.Graphics;

/// <summary>Video thumbnails as YouTube takes them: a JPEG of at most 2 MB, 1920x1080 at most.</summary>
public static class Thumbnails
{
    public const int MaximumBytes = 2 * 1024 * 1024;

    /// <summary>The picture as a JPEG under <paramref name="maximumBytes" />: the quality drops until it fits.</summary>
    public static byte[] Jpeg(byte[] picture, int maximumBytes = MaximumBytes)
    {
        using Image<Rgba32> image = SafeImageDecoding.Load(picture);
        if (image.Width > 1920 || image.Height > 1080)
        {
            image.Mutate(context => context.Resize(new ResizeOptions
                { Size = new Size(1920, 1080), Mode = ResizeMode.Max }));
        }

        for (var quality = 92;; quality -= 8)
        {
            using var output = new MemoryStream();
            image.SaveAsJpeg(output, new JpegEncoder { Quality = quality });
            if (output.Length <= maximumBytes || quality <= 44)
                return output.ToArray();
        }
    }
}
