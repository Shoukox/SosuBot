namespace SosuBot.Services.BackgroundServices;

/// <summary>
/// The rules both outbox workers deliver by (tracked scores, daily statistics reports): how often a delivery is tried,
/// how long to wait between tries, how often a lease is renewed and how fast one chat is written to. Each worker claims
/// its own table with its own SQL and keeps its own lease length.
/// </summary>
internal static class OutboxDelivery
{
    /// <summary>After this many failed tries a delivery is closed as failed instead of being sent again.</summary>
    public const int MaxAttempts = 5;

    public static readonly TimeSpan EmptyQueueDelay = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan ClaimFailureDelay = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan LeaseRenewalInterval = TimeSpan.FromSeconds(30);

    /// <summary>Telegram allows about one message per second to one chat.</summary>
    public static readonly TimeSpan PerChatSendInterval = TimeSpan.FromMilliseconds(1100);

    /// <summary>5 s, 10 s, 20 s … up to 5 minutes.</summary>
    public static TimeSpan RetryDelay(int attempt) =>
        TimeSpan.FromSeconds(Math.Min(300, 5 * Math.Pow(2, Math.Max(0, attempt - 1))));

    /// <summary>The error kept on the row: type and message, at most 2000 characters.</summary>
    public static string ErrorText(Exception exception)
    {
        string value = $"{exception.GetType().Name}: {exception.Message}";
        return value.Length <= 2000 ? value : value[..2000];
    }
}
