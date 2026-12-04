using CourseHub.BuildingBlocks.Application.IntegrationEvents;

namespace CourseHub.Modules.Billing.IntegrationEvents;

/// <summary>The invoice was paid. Enrollment confirms the enrollment (BIL-06).</summary>
public sealed record PaymentSucceeded(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid InvoiceId,
    Guid EnrollmentId,
    Guid CourseId,
    Guid StudentId,
    decimal Amount) : IIntegrationEvent;

/// <summary>The payment was declined. Enrollment cancels the pending enrollment (BIL-08).</summary>
public sealed record PaymentFailed(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid InvoiceId,
    Guid EnrollmentId,
    Guid CourseId,
    Guid StudentId,
    string? Reason) : IIntegrationEvent;

/// <summary>The invoice was not paid within 30 minutes (BIL-04). Enrollment cancels the pending enrollment (BIL-08).</summary>
public sealed record PaymentExpired(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid InvoiceId,
    Guid EnrollmentId,
    Guid CourseId,
    Guid StudentId) : IIntegrationEvent;

/// <summary>The payment was refunded (BIL-05). Enrollment cancels the enrollment (BIL-09).</summary>
public sealed record RefundCompleted(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid InvoiceId,
    Guid EnrollmentId,
    Guid CourseId,
    Guid StudentId,
    decimal Amount) : IIntegrationEvent;
