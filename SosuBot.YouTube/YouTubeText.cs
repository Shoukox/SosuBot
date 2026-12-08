using System.Globalization;
using System.Text;

namespace SosuBot.YouTube;

/// <summary>What YouTube accepts as a title and a description: no angle brackets, 100 characters and 5000 bytes.</summary>
public static class YouTubeText
{
    public const int MaximumTitleLength = 100;
    public const int MaximumDescriptionBytes = 5000;

    /// <summary>One line without angle brackets, cut with "…" to <see cref="MaximumTitleLength" /> characters.</summary>
    public static string Title(string title)
    {
        string line = string.Join(' ',
            WithoutAngleBrackets(title).ReplaceLineEndings(" ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return Cut(line, text => text.Length <= MaximumTitleLength);
    }

    /// <summary>The description without angle brackets, cut to <see cref="MaximumDescriptionBytes" /> bytes of UTF-8.</summary>
    public static string Description(string description) =>
        Cut(WithoutAngleBrackets(description).Trim(),
            text => Encoding.UTF8.GetByteCount(text) <= MaximumDescriptionBytes);

    // YouTube refuses a title or description with < or >; these look the same.
    private static string WithoutAngleBrackets(string text) => text.Replace('<', '‹').Replace('>', '›');

    /// <summary>The text, or as many of its first characters as fit with "…", never splitting one.</summary>
    private static string Cut(string text, Func<string, bool> fits)
    {
        if (fits(text))
            return text;

        int[] starts = StringInfo.ParseCombiningCharacters(text);
        for (int count = starts.Length - 1; count > 0; count--)
        {
            string candidate = text[..starts[count]].TrimEnd() + "…";
            if (fits(candidate))
                return candidate;
        }

        return "…";
    }
}
