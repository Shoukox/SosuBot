namespace SosuBot.Services;

/// <summary>A skin of the /settings list, named without ".osk".</summary>
public sealed record RenderSkin(string Name, bool IsOwn, bool IsSelected);

/// <summary>
/// The skins a user picks from in /settings: the selected one, their own uploads (the newest first), the built-in
/// skin, then everyone else's by name. Each skin is listed once, and only when the render server has it.
/// </summary>
public static class RenderSkinList
{
    public const string BuiltIn = "default";
    private const string Extension = ".osk";

    /// <summary>The <c>RenderSettings.SkinName</c> of a listed skin: only the built-in one has no ".osk".</summary>
    public static string ToSkinName(string name) => name == BuiltIn ? BuiltIn : name + Extension;

    public static IReadOnlyList<RenderSkin> Build(
        IEnumerable<string> available,
        IEnumerable<string> uploaded,
        string selected)
    {
        HashSet<string> all = available.Select(WithoutExtension).Append(BuiltIn).ToHashSet(StringComparer.Ordinal);
        List<string> own = uploaded.Select(WithoutExtension).Where(all.Contains).ToList();
        string selectedName = WithoutExtension(selected);
        string[] first = all.Contains(selectedName) ? [selectedName] : [];

        return first
            .Concat(own)
            .Append(BuiltIn)
            .Concat(all.Order(StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .Select(name => new RenderSkin(name, own.Contains(name), name == selectedName))
            .ToList();
    }

    private static string WithoutExtension(string skin) =>
        skin.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ? skin[..^Extension.Length] : skin;
}
