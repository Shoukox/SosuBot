namespace SosuBot.Database.Database.Models
{
    public record RenderSettings
    {
        public int VideoWidth { get; set; } = 1280;
        public int VideoHeight { get; set; } = 720;
        public string Encoder { get; set; } = "h264_nvenc";
        public string SkinName { get; set; } = "default";
        public double GeneralVolume { get; set; } = 0.5;
        public double MusicVolume { get; set; } = 0.5;
        public double SampleVolume { get; set; } = 0.5;
        public double BackgroundDim { get; set; } = 0.95;
        public double CursorSize { get; set; } = 1.0;
        public bool SkipIntro { get; set; } = true;
        public bool HitErrorMeter { get; set; } = true;
        public bool AimErrorMeter { get; set; } = false;
        public bool HPBar { get; set; } = true;
        public bool ShowPP { get; set; } = true;
        public bool HitCounter { get; set; } = true;
        public bool IgnoreFailsInReplays { get; set; } = false;
        public bool Video { get; set; } = false;
        public bool Storyboard { get; set; } = false;
        public bool Mods { get; set; } = true;
        public bool KeyOverlay { get; set; } = true;
        public bool Combo { get; set; } = true;
        public bool Leaderboard { get; set; } = false;
        public bool StrainGraph { get; set; } = true;
        public bool MotionBlur { get; set; } = false;
        public bool BeatmapColors { get; set; } = false;
        public bool BeatmapHitsounds { get; set; } = false;
        public bool UseExperimentalRenderer { get; set; } = false;
        public double ManiaScrollSpeed { get; set; } = 25.0;
        public bool ManiaScrollDirectionUp { get; set; } = false;

        // These properties are populated only for a single autoplay render job.
        // They are kept in the per-user settings JSON for backwards-compatible
        // transport to the render server.
        public bool UseAutoPlay { get; set; } = false;
        public int? AutoBeatmapId { get; set; }
        public string[] AutoMods { get; set; } = [];
    }
}
