namespace CourseHub.Modules.Notifications.Domain.Messages;

/// <summary>Why the enrollment ended, in this context's own words (translated from Enrollment's event).</summary>
internal enum CancellationCause
{
    StudentCancelled,
    PaymentDeclined,
    PaymentTimedOut,
    Refunded
}

/// <summary>
/// DDD <b>domain service</b>: business logic that belongs to no single entity. Choosing the text of a message
/// is a business decision (NTF-01, NTF-04), not a technical one, so it lives in the domain.
/// Stateless and free of I/O, so it is trivially unit-testable.
/// </summary>
internal static class MessageComposer
{
    /// <summary>NTF-01: the enrollment is confirmed.</summary>
    public static MessageContent Confirmation(Recipient recipient, string courseTitle) =>
        MessageContent.Of(
            $"You are enrolled in \"{courseTitle}\"",
            $"Hello {recipient.FullName},\n\nYour payment was received and your enrollment in \"{courseTitle}\" is confirmed.\n\nCourseHub");

    /// <summary>NTF-04: the text says why. A refund gives ONE message ("refund complete"), not a second one for the cancellation.</summary>
    public static MessageContent Cancellation(Recipient recipient, string courseTitle, CancellationCause cause)
    {
        var (subject, text) = cause switch
        {
            CancellationCause.Refunded => (
                $"Your refund for \"{courseTitle}\" is complete",
                $"Your refund was completed successfully, and your enrollment in \"{courseTitle}\" is cancelled."),
            CancellationCause.PaymentDeclined => (
                $"Your enrollment in \"{courseTitle}\" was cancelled",
                $"Your payment was declined, so your enrollment in \"{courseTitle}\" was cancelled. You can enroll again."),
            CancellationCause.PaymentTimedOut => (
                $"Your enrollment in \"{courseTitle}\" was cancelled",
                $"The time to pay ran out, so your enrollment in \"{courseTitle}\" was cancelled. You can enroll again."),
            _ => (
                $"Your enrollment in \"{courseTitle}\" is cancelled",
                $"Your enrollment in \"{courseTitle}\" was cancelled successfully.")
        };

        return MessageContent.Of(subject, $"Hello {recipient.FullName},\n\n{text}\n\nCourseHub");
    }
}
