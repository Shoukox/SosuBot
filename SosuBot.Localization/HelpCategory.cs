namespace SosuBot.Localization;

/// <summary>One section of /help: a button with <see cref="Title" />, and the commands shown after pressing it.</summary>
/// <param name="Key">The same in every language; the button's callback data carries it.</param>
public sealed record HelpCategory(string Key, string Title, IReadOnlyList<HelpEntry> Entries);

/// <summary>
/// A command (or a thing to send, like a replay file) in /help: how to write it, what it does and an example to copy.
/// </summary>
/// <param name="Usage">The command with its arguments, <c>[optional]</c>, and its aliases, e.g. "/user [nick], /u".</param>
/// <param name="Example">What to send, or <c>null</c> when <paramref name="Usage" /> already is that.</param>
public sealed record HelpEntry(string Usage, string Description, string? Example = null);
