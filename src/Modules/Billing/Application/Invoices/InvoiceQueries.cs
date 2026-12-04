using CourseHub.BuildingBlocks.Application.Messaging;

namespace CourseHub.Modules.Billing.Application.Invoices;

internal sealed record GetMyInvoicesQuery(Guid StudentId) : IQuery<IReadOnlyList<InvoiceDto>>;

internal sealed record GetInvoiceQuery(Guid InvoiceId, Guid StudentId) : IQuery<InvoiceDto>;

internal sealed record InvoiceDto(
    Guid Id,
    Guid EnrollmentId,
    Guid CourseId,
    decimal Amount,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset DueAt,
    DateTimeOffset? PaidAt,
    DateTimeOffset? RefundableUntil,
    DateTimeOffset? RefundedAt,
    IReadOnlyList<PaymentAttemptDto> Attempts);

internal sealed record PaymentAttemptDto(bool Succeeded, string? GatewayReference, string? FailureReason, DateTimeOffset AttemptedAt);
