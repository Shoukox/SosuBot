namespace SosuBot.Database.Models;

/// <summary>
/// How commands that can answer either way answer in a chat (/user and /score): as text, or as a picture like /userp
/// and /scorep. Chosen in /start.
/// </summary>
public enum ReplyStyle
{
    Text = 0,
    Pictures = 1
}
