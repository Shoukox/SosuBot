namespace SosuBot.YouTube;

/// <summary>
/// The section <c>YouTubeConfiguration</c> of appsettings.json: the channel /postvideo offers to upload its video to,
/// and the OAuth client and refresh token of the channel's Google account (scope <c>youtube.upload</c>).
/// </summary>
public sealed class YouTubeConfiguration
{
    /// <summary>The channel's address, shown in the question, such as https://www.youtube.com/@channel.</summary>
    public string ChannelUrl { get; set; } = "";

    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";

    /// <summary>A refresh token of the account that owns the channel; it never expires once the app is in production.</summary>
    public string RefreshToken { get; set; } = "";

    /// <summary><c>public</c>, <c>unlisted</c> or <c>private</c>.</summary>
    public string PrivacyStatus { get; set; } = "public";

    /// <summary>The video's category on YouTube; 20 is Gaming.</summary>
    public string CategoryId { get; set; } = "20";

    /// <summary>
    /// Whether every value needed to upload is filled in. A placeholder of the template, such as
    /// <c>&lt;client id&gt;</c>, counts as empty.
    /// </summary>
    public bool IsConfigured =>
        new[] { ChannelUrl, ClientId, ClientSecret, RefreshToken }.All(value =>
            !string.IsNullOrWhiteSpace(value) && !value.TrimStart().StartsWith('<'));
}
