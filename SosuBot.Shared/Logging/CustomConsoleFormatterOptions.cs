using Microsoft.Extensions.Logging.Console;

namespace SosuBot.Shared.Logging;

public sealed class CustomConsoleFormatterOptions : ConsoleFormatterOptions
{
    public string? CustomPrefix { get; set; }
}