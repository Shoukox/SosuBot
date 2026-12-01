using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using SosuBot.Graphics;
using SosuBot.Localization;

namespace SosuBot.Services;

/// <summary>
/// The picture /start shows with its question about text or picture answers. The two examples are files next to the
/// bot (<see cref="TextExamplePath" />, <see cref="PicturesExamplePath" />): replace them to change the picture. It is
/// drawn once per language and kept.
/// </summary>
public sealed class ReplyStyleExamples(ReplyStyleExamplesGenerator generator, ILogger<ReplyStyleExamples> logger)
{
    public static string TextExamplePath => Path.Combine(AppContext.BaseDirectory, "Resources", "Start", "text.png");
    public static string PicturesExamplePath => Path.Combine(AppContext.BaseDirectory, "Resources", "Start", "pictures.png");

    private readonly ConcurrentDictionary<string, byte[]> _pictures = new();

    public MemoryStream PictureFor(ILocalization language)
    {
        byte[] picture = _pictures.GetOrAdd(language.start_example_text + "|" + language.start_example_pictures, _ =>
        {
            using MemoryStream drawn = generator.Generate(Read(TextExamplePath), Read(PicturesExamplePath),
                language.start_example_text, language.start_example_pictures);
            return drawn.ToArray();
        });
        return new MemoryStream(picture, writable: false);
    }

    private byte[]? Read(string path)
    {
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Without the file its frame stays empty; the question still works.
            logger.LogWarning(exception, "The /start example {Path} could not be read", path);
            return null;
        }
    }
}
