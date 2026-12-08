using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace SosuBot.Graphics;

/// <summary>
/// A font osu!lazer ships as a BMFont (binary <c>.bin</c> and one atlas page), such as Venera and Torus. SixLabors.Fonts
/// cannot read these, so the glyphs are cut out of the atlas. Sizes are osu!'s: the fonts are made at 100px, and a
/// <c>size</c> of 25 draws them at a quarter of that, as an <c>OsuSpriteText</c> with <c>Font.With(size: 25)</c> does.
/// </summary>
internal sealed class BitmapFont
{
    private readonly Image<Rgba32> _atlas;
    private readonly Dictionary<int, Glyph> _glyphs = new();
    private readonly Dictionary<(int, int), int> _kerning = new();
    private readonly float _generatedSize;

    private BitmapFont(Stream description, Image<Rgba32> atlas)
    {
        _atlas = atlas;
        using var bytes = new MemoryStream();
        description.CopyTo(bytes);
        ReadOnlySpan<byte> data = bytes.ToArray();
        if (data.Length < 4 || data[0] != 'B' || data[1] != 'M' || data[2] != 'F' || data[3] != 3)
            throw new InvalidDataException("Not a BMFont v3 binary.");

        _generatedSize = 100;
        for (var position = 4; position + 5 <= data.Length;)
        {
            byte type = data[position];
            int length = BinaryPrimitives.ReadInt32LittleEndian(data[(position + 1)..]);
            ReadOnlySpan<byte> block = data.Slice(position + 5, length);
            position += 5 + length;

            switch (type)
            {
                case 1:
                    _generatedSize = Math.Abs(BinaryPrimitives.ReadInt16LittleEndian(block));
                    break;
                case 4:
                    for (var i = 0; i + 20 <= block.Length; i += 20)
                    {
                        ReadOnlySpan<byte> glyph = block[i..];
                        _glyphs[BinaryPrimitives.ReadInt32LittleEndian(glyph)] = new Glyph(
                            BinaryPrimitives.ReadUInt16LittleEndian(glyph[4..]),
                            BinaryPrimitives.ReadUInt16LittleEndian(glyph[6..]),
                            BinaryPrimitives.ReadUInt16LittleEndian(glyph[8..]),
                            BinaryPrimitives.ReadUInt16LittleEndian(glyph[10..]),
                            BinaryPrimitives.ReadInt16LittleEndian(glyph[12..]),
                            BinaryPrimitives.ReadInt16LittleEndian(glyph[14..]),
                            BinaryPrimitives.ReadInt16LittleEndian(glyph[16..]));
                    }

                    break;
                case 5:
                    for (var i = 0; i + 10 <= block.Length; i += 10)
                    {
                        ReadOnlySpan<byte> pair = block[i..];
                        _kerning[(BinaryPrimitives.ReadInt32LittleEndian(pair), BinaryPrimitives.ReadInt32LittleEndian(pair[4..]))] =
                            BinaryPrimitives.ReadInt16LittleEndian(pair[8..]);
                    }

                    break;
            }
        }
    }

    /// <summary>A font of osu!'s resources, such as <c>Venera/Venera-Bold</c>.</summary>
    public static BitmapFont Load(string name)
    {
        using Stream description = LazerResources.Open($"Fonts/{name}.bin");
        return new BitmapFont(description, LazerResources.LoadImage($"Fonts/{name}_0.png"));
    }

    /// <summary>The advance of the text: what an osu! sprite text is wide, <paramref name="spacing" /> between letters.</summary>
    public float Width(string text, float size, float spacing = 0)
    {
        float width = 0;
        int? previous = null;
        foreach (int character in Characters(text))
        {
            if (!_glyphs.TryGetValue(character, out Glyph glyph))
                continue;
            if (previous is { } before)
                width += (Kerning(before, character) * Scale(size)) + spacing;
            width += glyph.Advance * Scale(size);
            previous = character;
        }

        return width;
    }

    /// <summary>The top and bottom of the ink of the text below the top of its line, at this size.</summary>
    public (float Top, float Bottom) InkBounds(string text, float size)
    {
        float top = float.MaxValue, bottom = float.MinValue;
        foreach (int character in Characters(text))
        {
            if (!_glyphs.TryGetValue(character, out Glyph glyph) || glyph.Height == 0)
                continue;
            top = Math.Min(top, glyph.OffsetY * Scale(size));
            bottom = Math.Max(bottom, (glyph.OffsetY + glyph.Height) * Scale(size));
        }

        return top > bottom ? (0, size) : (top, bottom);
    }

    /// <summary>
    /// Draws the text with its line's top-left corner at (<paramref name="x" />, <paramref name="top" />) in pixels.
    /// <paramref name="color" /> gives the colour at a height from 0 (the line's top) to 1 (its bottom, one
    /// <paramref name="size" /> below), which is how osu! spreads a vertical gradient over a sprite text.
    /// </summary>
    public void Draw(Image<Rgba32> target, string text, float x, float top, float size, Func<float, Rgba32> color,
        float spacing = 0)
    {
        float scale = Scale(size);
        int? previous = null;
        foreach (int character in Characters(text))
        {
            if (!_glyphs.TryGetValue(character, out Glyph glyph))
                continue;
            if (previous is { } before)
                x += Kerning(before, character) * scale + spacing;
            previous = character;

            if (glyph.Width > 0 && glyph.Height > 0)
                DrawGlyph(target, glyph, x + glyph.OffsetX * scale, top + glyph.OffsetY * scale, scale, top, size, color);
            x += glyph.Advance * scale;
        }
    }

    private void DrawGlyph(Image<Rgba32> target, Glyph glyph, float left, float glyphTop, float scale, float lineTop,
        float size, Func<float, Rgba32> color)
    {
        int width = Math.Max(1, (int)MathF.Round(glyph.Width * scale));
        int height = Math.Max(1, (int)MathF.Round(glyph.Height * scale));
        int originX = (int)MathF.Round(left), originY = (int)MathF.Round(glyphTop);
        using Image<Rgba32> placed = _atlas.Clone(image => image
            .Crop(new Rectangle(glyph.X, glyph.Y, glyph.Width, glyph.Height))
            .Resize(width, height));

        placed.ProcessPixelRows(target, (source, destination) =>
        {
            for (var row = 0; row < source.Height; row++)
            {
                int y = originY + row;
                if (y < 0 || y >= destination.Height)
                    continue;

                Rgba32 tint = color(Math.Clamp((y + 0.5f - lineTop) / size, 0, 1));
                Span<Rgba32> from = source.GetRowSpan(row), to = destination.GetRowSpan(y);
                for (var column = 0; column < from.Length; column++)
                {
                    int targetX = originX + column;
                    if (targetX < 0 || targetX >= to.Length || from[column].A == 0)
                        continue;
                    // The atlas is white with the glyph in its alpha: the colour replaces white.
                    Blend(ref to[targetX], tint, from[column].A / 255f * tint.A / 255f);
                }
            }
        });
    }

    internal static void Blend(ref Rgba32 under, Rgba32 over, float alpha)
    {
        float underAlpha = under.A / 255f;
        float outAlpha = alpha + underAlpha * (1 - alpha);
        if (outAlpha <= 0)
            return;

        byte Channel(byte top, byte bottom) =>
            (byte)Math.Clamp((top * alpha + bottom * underAlpha * (1 - alpha)) / outAlpha, 0, 255);

        under = new Rgba32(Channel(over.R, under.R), Channel(over.G, under.G), Channel(over.B, under.B),
            (byte)Math.Clamp(outAlpha * 255, 0, 255));
    }

    private float Scale(float size) => size / _generatedSize;

    private int Kerning(int first, int second) => _kerning.GetValueOrDefault((first, second));

    private static IEnumerable<int> Characters(string text)
    {
        for (var i = 0; i < text.Length; i += char.IsSurrogatePair(text, i) ? 2 : 1)
            yield return char.ConvertToUtf32(text, i);
    }

    private readonly record struct Glyph(int X, int Y, int Width, int Height, int OffsetX, int OffsetY, int Advance);
}
