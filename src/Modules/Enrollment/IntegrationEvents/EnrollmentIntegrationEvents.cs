using CourseHub.BuildingBlocks.Application.IntegrationEvents;

namespace CourseHub.Modules.Enrollment.IntegrationEvents;

/// <summary>A student took a seat (new, or promoted from the waitlist). Billing issues the invoice (BIL-01).</summary>
public sealed record EnrollmentCreated(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid EnrollmentId,
    Guid CourseId,
    Guid StudentId,
    bool PromotedFromWaitlist) : IIntegrationEvent;

/// <summary>The enrollment was paid and confirmed. Notifications tells the student (NTF-01).</summary>
public sealed record EnrollmentConfirmed(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid EnrollmentId,
    Guid CourseId,
    Guid StudentId) : IIntegrationEvent;

/// <summary>The enrollment was cancelled. <see cref="Reason"/> is one of <see cref="CancellationReasons"/>.</summary>
public sealed record EnrollmentCancelled(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid EnrollmentId,
    Guid CourseId,
    Guid StudentId,
    string Reason) : IIntegrationEvent;

/// <summary>The published values of <see cref="EnrollmentCancelled.Reason"/>: strings, so consumers don't depend on our enum.</summary>
public static class CancellationReasons
{
    public const string StudentCancelled = nameof(StudentCancelled);
    public const string PaymentFailed = nameof(PaymentFailed);
    public const string PaymentExpired = nameof(PaymentExpired);
    public const string Refunded = nameof(Refunded);
}
