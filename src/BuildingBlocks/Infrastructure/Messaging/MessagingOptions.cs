namespace CourseHub.BuildingBlocks.Infrastructure.Messaging;

/// <summary>Settings for the outbox and inbox processors ("Messaging" section in appsettings).</summary>
public sealed class MessagingOptions
{
    public const string SectionName = "Messaging";

    /// <summary>How often each processor looks for pending messages.</summary>
    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Maximum messages handled per poll.</summary>
    public int BatchSize { get; set; } = 20;

    /// <summary>After this many failed attempts a message is left for manual inspection (its last error is stored).</summary>
    public int MaxAttempts { get; set; } = 5;

    internal static string Truncate(Exception exception)
    {
        var text = exception.GetBaseException().Message;
        return text.Length <= MessagingModelBuilderExtensions.ErrorMaxLength
            ? text
            : text[..MessagingModelBuilderExtensions.ErrorMaxLength];
    }
}
