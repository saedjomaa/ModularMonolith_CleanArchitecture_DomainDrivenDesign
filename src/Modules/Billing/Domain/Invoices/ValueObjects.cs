using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Billing.Domain.Invoices;

internal readonly record struct InvoiceId(Guid Value)
{
    public static InvoiceId New() => new(Guid.CreateVersion7());
}

internal readonly record struct PaymentAttemptId(Guid Value)
{
    public static PaymentAttemptId New() => new(Guid.CreateVersion7());
}

internal readonly record struct EnrollmentId(Guid Value);

internal readonly record struct CourseId(Guid Value);

internal readonly record struct StudentId(Guid Value);

/// <summary>BIL-04: how long a student has to pay an invoice (30 minutes by default; configurable for tests).</summary>
internal sealed record PaymentWindow
{
    public static readonly PaymentWindow Standard = new(TimeSpan.FromMinutes(30));

    private PaymentWindow(TimeSpan length) => Length = length;

    public TimeSpan Length { get; }

    public static PaymentWindow Of(TimeSpan length) =>
        length > TimeSpan.Zero ? new PaymentWindow(length) : throw new ArgumentOutOfRangeException(nameof(length));

    public DateTimeOffset DueFrom(DateTimeOffset start) => start + Length;
}

/// <summary>BIL-05: a refund is allowed only within 14 days of payment.</summary>
internal sealed record RefundWindow
{
    public static readonly RefundWindow Standard = new(TimeSpan.FromDays(14));

    private RefundWindow(TimeSpan length) => Length = length;

    public TimeSpan Length { get; }

    public DateTimeOffset ClosesAt(DateTimeOffset paidAt) => paidAt + Length;

    public bool IsOpen(DateTimeOffset paidAt, DateTimeOffset now) => now <= ClosesAt(paidAt);
}

internal enum InvoiceStatus
{
    /// <summary>Waiting for payment (within the payment window).</summary>
    Unpaid,
    Paid,

    /// <summary>The payment was declined (BIL-03). Closed.</summary>
    Failed,

    /// <summary>Not paid within the payment window (BIL-04). Closed.</summary>
    Expired,

    /// <summary>The enrollment was cancelled before payment (BIL-10). Closed.</summary>
    Cancelled,
    Refunded
}

/// <summary>What the payment gateway answered. A value object: it is just data, compared by value.</summary>
internal sealed record PaymentOutcome(bool Succeeded, string? GatewayReference, string? FailureReason)
{
    public static PaymentOutcome Success(string reference) => new(true, reference, null);

    public static PaymentOutcome Declined(string reason) => new(false, null, reason);
}
