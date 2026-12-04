using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Billing.Domain.Invoices;

namespace CourseHub.UnitTests.Billing;

public class InvoiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static Invoice Issue() =>
        Invoice.Issue(
            new EnrollmentId(Guid.NewGuid()),
            new CourseId(Guid.NewGuid()),
            new StudentId(Guid.NewGuid()),
            Money.Create(150m).Value,
            Now,
            PaymentWindow.Standard);

    [Fact]
    public void Issue_creates_an_unpaid_invoice_due_in_30_minutes() // BIL-01, BIL-04
    {
        var invoice = Issue();

        invoice.Status.ShouldBe(InvoiceStatus.Unpaid);
        invoice.Amount.Amount.ShouldBe(150m);
        invoice.DueAt.ShouldBe(Now.AddMinutes(30));
    }

    [Fact]
    public void Successful_payment_marks_it_paid_and_raises_PaymentSucceeded() // BIL-03, BIL-06
    {
        var invoice = Issue();

        invoice.RecordPayment(PaymentOutcome.Success("ref-1"), Now.AddMinutes(5)).IsSuccess.ShouldBeTrue();

        invoice.Status.ShouldBe(InvoiceStatus.Paid);
        invoice.Attempts.ShouldHaveSingleItem().Succeeded.ShouldBeTrue();
        invoice.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<PaymentSucceededDomainEvent>();
    }

    [Fact]
    public void Declined_payment_closes_the_invoice() // BIL-03, BIL-08
    {
        var invoice = Issue();

        invoice.RecordPayment(PaymentOutcome.Declined("card declined"), Now).IsSuccess.ShouldBeTrue();

        invoice.Status.ShouldBe(InvoiceStatus.Failed);
        invoice.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<PaymentFailedDomainEvent>();
    }

    [Fact]
    public void A_paid_invoice_cannot_be_paid_again() // BIL-02
    {
        var invoice = Issue();
        invoice.RecordPayment(PaymentOutcome.Success("ref-1"), Now);

        invoice.RecordPayment(PaymentOutcome.Success("ref-2"), Now).Error.ShouldBe(InvoiceErrors.AlreadyPaid);
        invoice.Attempts.Count.ShouldBe(1);
    }

    [Fact]
    public void Payment_after_the_window_fails() // BIL-04
    {
        var invoice = Issue();

        invoice.RecordPayment(PaymentOutcome.Success("ref"), Now.AddMinutes(30)).Error.ShouldBe(InvoiceErrors.PaymentWindowClosed);
    }

    [Fact]
    public void Expire_only_when_overdue() // BIL-04
    {
        var invoice = Issue();

        invoice.Expire(Now.AddMinutes(29)).Error.ShouldBe(InvoiceErrors.NotOverdue);
        invoice.Expire(Now.AddMinutes(30)).IsSuccess.ShouldBeTrue();

        invoice.Status.ShouldBe(InvoiceStatus.Expired);
        invoice.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<PaymentExpiredDomainEvent>();
    }

    [Fact]
    public void Refund_within_14_days_succeeds() // BIL-05
    {
        var invoice = Issue();
        invoice.RecordPayment(PaymentOutcome.Success("ref"), Now);
        invoice.ClearDomainEvents();

        invoice.Refund(Now.AddDays(14)).IsSuccess.ShouldBeTrue();

        invoice.Status.ShouldBe(InvoiceStatus.Refunded);
        invoice.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<RefundCompletedDomainEvent>();
    }

    [Fact]
    public void Refund_after_14_days_fails() // BIL-05
    {
        var invoice = Issue();
        invoice.RecordPayment(PaymentOutcome.Success("ref"), Now);

        invoice.Refund(Now.AddDays(14).AddSeconds(1)).Error.ShouldBe(InvoiceErrors.RefundWindowClosed);
    }

    [Fact]
    public void Refund_of_an_unpaid_invoice_fails() =>
        Issue().Refund(Now).Error.ShouldBe(InvoiceErrors.NotPaid);

    [Fact]
    public void Cancel_if_unpaid_closes_only_unpaid_invoices() // BIL-10
    {
        var unpaid = Issue();
        var paid = Issue();
        paid.RecordPayment(PaymentOutcome.Success("ref"), Now);

        unpaid.CancelIfUnpaid(Now).ShouldBeTrue();
        unpaid.Status.ShouldBe(InvoiceStatus.Cancelled);
        paid.CancelIfUnpaid(Now).ShouldBeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Money_must_be_positive(double amount) =>
        Money.Create((decimal)amount).IsFailure.ShouldBeTrue();
}
