namespace SosuBot.Calculators;

/// <summary>Where <see cref="PlayEvaluator" /> gets <c>.osu</c> files: the beatmap cache in the bot, a folder in tests.</summary>
public interface IBeatmapFileSource
{
    /// <param name="checksum">MD5 of the current file (the osu! API's <c>checksum</c>), so an outdated copy is replaced.</param>
    Task<Stream> OpenAsync(int beatmapId, string? checksum, CancellationToken cancellationToken);
}
