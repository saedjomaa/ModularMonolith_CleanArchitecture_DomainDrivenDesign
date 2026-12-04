using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Billing.Domain.Invoices;

internal static class InvoiceErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Billing.InvoiceNotFound", "The invoice was not found.");

    public static readonly Error AlreadyPaid =
        Error.Conflict("Billing.AlreadyPaid", "The invoice is already paid."); // BIL-02

    public static readonly Error PaymentWindowClosed =
        Error.Conflict("Billing.PaymentWindowClosed", "The payment time for this invoice has passed; the invoice has expired."); // BIL-04

    public static readonly Error NotPaid =
        Error.Conflict("Billing.NotPaid", "Only a paid invoice can be refunded.");

    public static readonly Error RefundWindowClosed =
        Error.Conflict("Billing.RefundWindowClosed", "A refund is allowed only within 14 days of payment."); // BIL-05

    public static readonly Error NotOverdue =
        Error.Conflict("Billing.NotOverdue", "The invoice is not overdue.");

    /// <summary>Representative error for documentation; <see cref="NotOpen"/> returns it with the status.</summary>
    public static readonly Error NotOpenDoc =
        Error.Conflict("Billing.InvoiceClosed", "The invoice is closed (failed, expired or cancelled).");

    public static Error NotOpen(InvoiceStatus status) =>
        Error.Conflict(NotOpenDoc.Code, $"The invoice is {status} and can no longer be paid.");
}
