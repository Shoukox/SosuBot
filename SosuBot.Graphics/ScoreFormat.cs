using System.Globalization;

namespace SosuBot.Graphics;

/// <summary>
/// How the bot shows the numbers and the grade of a score, in text and on pictures alike. Always the invariant
/// culture, so the host's language never turns 91.37 into «91,37».
/// </summary>
public static class ScoreFormat
{
    private const string Missing = "—";

    public static string Number(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

    /// <summary>
    /// Accuracy in percent, without the sign, with two decimals cut off rather than rounded, the way osu! shows it:
    /// 97.2756% is 97.27, and 99.999% never turns into 100.00.
    /// </summary>
    public static string Accuracy(double? percent) =>
        percent is { } value && double.IsFinite(value)
            // The API sends accuracy as a float: 0.9137f is 91.36999… once widened to a double. Rounding the hundredths
            // at the third digit first keeps it from dropping to 91.36; only an accuracy within 0.00001% of the next
            // hundredth is moved up.
            ? Number(Math.Floor(Math.Round(Math.Clamp(value, 0, 100) * 100, 3)) / 100, "0.00")
            : Missing;

    /// <summary>Accuracy from osu!'s 0–1 fraction.</summary>
    public static string AccuracyOfFraction(double? fraction) => Accuracy(fraction * 100);

    /// <summary>Star rating rounded to two decimals, as the website shows it.</summary>
    public static string Stars(double? stars) =>
        stars is { } value && double.IsFinite(value) ? Number(Math.Max(value, 0), "0.00") : Missing;

    /// <summary>The pp of a play, two decimals.</summary>
    public static string Pp(double? pp) =>
        pp is { } value && double.IsFinite(value) ? Number(value, "0.00") : Missing;

    /// <summary>The pp of a play rounded to a whole number, as the website lists best scores: «540», «1,204».</summary>
    public static string WholePp(double? pp) =>
        pp is { } value && double.IsFinite(value)
            ? Number(Math.Round(value, MidpointRounding.AwayFromZero), "N0")
            : Missing;

    /// <summary>
    /// The rank a score is shown with: the API's rank (XH, X, SH, S, A … D), or F when the play failed. osu! keeps the
    /// rank the play would have had at the point of failing, but players see F.
    /// </summary>
    public static string RankOf(string? rank, bool? passed) =>
        passed == false || string.IsNullOrWhiteSpace(rank) ? "F" : rank.Trim().ToUpperInvariant();

    /// <summary>The grade as players say it: XH and X are SS, SH and S are S. Silver or gold is the colour's job.</summary>
    public static string Grade(string? rank) => rank?.Trim().ToUpperInvariant() switch
    {
        "XH" or "X" => "SS",
        "SH" or "S" => "S",
        "A" or "B" or "C" or "D" => rank.Trim().ToUpperInvariant(),
        _ => "F"
    };

    /// <summary>Whether the grade is the silver one (Hidden or Flashlight).</summary>
    public static bool IsSilver(string? rank) => rank?.Trim().ToUpperInvariant() is "XH" or "SH";
}
