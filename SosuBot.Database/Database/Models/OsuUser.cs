using SosuBot.Database.Database.Models;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

// ReSharper disable InconsistentNaming

namespace SosuBot.Database.Models;

public record OsuUser
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public long TelegramId { get; set; }
    public long OsuUserId { get; set; } = -1;

    [StringLength(maximumLength: 15, MinimumLength = 3)]
    public string OsuUsername { get; set; } = "";
    public Playmode OsuMode { get; set; } = Playmode.Osu;
    public double StdPPValue { get; set; }
    public double TaikoPPValue { get; set; }
    public double CatchPPValue { get; set; }
    public double ManiaPPValue { get; set; }

    // Nullable values distinguish a missing historical snapshot from a real zero.
    public double? StdAccuracyValue { get; set; }
    public double? TaikoAccuracyValue { get; set; }
    public double? CatchAccuracyValue { get; set; }
    public double? ManiaAccuracyValue { get; set; }
    public long? StdPlayTimeValue { get; set; }
    public long? TaikoPlayTimeValue { get; set; }
    public long? CatchPlayTimeValue { get; set; }
    public long? ManiaPlayTimeValue { get; set; }

    public bool IsAdmin { get; set; }

    /// <summary>The settings of the active preset of <see cref="RenderPresets" />.</summary>
    public RenderSettings RenderSettings { get; set; } = new();
    public RenderPresets RenderPresets { get; set; } = new();

    /// <summary>The skins the user uploaded with /setskin ("name.osk"), the newest first.</summary>
    public List<string> UploadedSkins { get; set; } = [];

    /// <summary>Puts the current settings away and makes the settings of <paramref name="preset" /> current.</summary>
    public void SwitchRenderPreset(int preset)
    {
        if (preset is < 1 or > RenderPresets.Count || preset == RenderPresets.Active)
            return;

        RenderPresets.Inactive[RenderPresets.Active] = RenderSettings;
        RenderSettings = RenderPresets.Inactive.Remove(preset, out RenderSettings? saved) ? saved : new RenderSettings();
        RenderPresets.Active = preset;
    }

    public void RememberUploadedSkin(string skinName)
    {
        UploadedSkins.Remove(skinName);
        UploadedSkins.Insert(0, skinName);
    }
}
