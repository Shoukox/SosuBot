namespace SosuBot.Database.Database.Models
{
    /// <summary>
    /// The render presets of one user. The settings of the active preset are <c>OsuUser.RenderSettings</c>; only the
    /// other presets are kept here, a missing one has the default settings.
    /// </summary>
    public record RenderPresets
    {
        public const int Count = 3;

        public int Active { get; set; } = 1;
        public Dictionary<int, RenderSettings> Inactive { get; set; } = [];
    }
}
