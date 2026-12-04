using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Billing.Domain.Invoices.Rules;

/// <summary>BIL-02: a paid invoice is immutable, so it can't be paid again.</summary>
internal sealed class PaidInvoiceCannotBePaidAgainRule(InvoiceStatus status) : IBusinessRule
{
    public Error Error => InvoiceErrors.AlreadyPaid;

    public bool IsBroken() => status is InvoiceStatus.Paid or InvoiceStatus.Refunded;
}

/// <summary>A failed, expired or cancelled invoice is closed.</summary>
internal sealed class ClosedInvoiceCannotBePaidRule(InvoiceStatus status) : IBusinessRule
{
    public Error Error => InvoiceErrors.NotOpen(status);

    public bool IsBroken() => status is InvoiceStatus.Failed or InvoiceStatus.Expired or InvoiceStatus.Cancelled;
}

/// <summary>BIL-04: payment is accepted only within the payment window.</summary>
internal sealed class PaymentMustBeWithinPaymentWindowRule(DateTimeOffset dueAt, DateTimeOffset now) : IBusinessRule
{
    public Error Error => InvoiceErrors.PaymentWindowClosed;

    public bool IsBroken() => now >= dueAt;
}

internal sealed class OnlyPaidInvoiceCanBeRefundedRule(InvoiceStatus status) : IBusinessRule
{
    public Error Error => InvoiceErrors.NotPaid;

    public bool IsBroken() => status != InvoiceStatus.Paid;
}

/// <summary>BIL-05: a refund is allowed only within 14 days of payment.</summary>
internal sealed class RefundMustBeWithinRefundWindowRule(DateTimeOffset? paidAt, DateTimeOffset now) : IBusinessRule
{
    public Error Error => InvoiceErrors.RefundWindowClosed;

    public bool IsBroken() => paidAt is not { } paid || !RefundWindow.Standard.IsOpen(paid, now);
}
