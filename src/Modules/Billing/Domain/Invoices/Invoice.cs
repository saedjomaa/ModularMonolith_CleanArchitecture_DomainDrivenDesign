using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Billing.Domain.Invoices.Rules;

namespace CourseHub.Modules.Billing.Domain.Invoices;

/*
 Why are payment attempts INSIDE the Invoice aggregate instead of a separate Payment aggregate?
 Paying changes the invoice's status and records the attempt; refunding depends on when it was paid.
 These must be consistent together, so they belong to ONE aggregate, changed in ONE transaction.
 A separate Payment aggregate would force a two-aggregate transaction or eventual consistency inside billing,
 for no benefit.
*/

/// <summary>What a student owes for one enrollment, and its payment attempts. Aggregate root (BIL-01 … BIL-05, BIL-10).</summary>
internal sealed class Invoice : AggregateRoot<InvoiceId>
{
    private readonly List<PaymentAttempt> _attempts = [];

    /// <summary>Required by EF Core.</summary>
    private Invoice()
    {
    }

    private Invoice(EnrollmentId enrollmentId, CourseId courseId, StudentId studentId, Money amount, DateTimeOffset now, PaymentWindow window)
        : base(InvoiceId.New())
    {
        EnrollmentId = enrollmentId;
        CourseId = courseId;
        StudentId = studentId;
        Amount = amount;
        Status = InvoiceStatus.Unpaid;
        CreatedAt = now;
        DueAt = window.DueFrom(now); // BIL-04, BIL-11
    }

    public EnrollmentId EnrollmentId { get; private set; }

    public CourseId CourseId { get; private set; }

    public StudentId StudentId { get; private set; }

    /// <summary>BIL-02: set once at creation; there is no method that changes it.</summary>
    public Money Amount { get; private set; } = null!;

    public InvoiceStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    public DateTimeOffset? PaidAt { get; private set; }

    public DateTimeOffset? RefundedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<PaymentAttempt> Attempts => _attempts.AsReadOnly();

    public DateTimeOffset? RefundableUntil => PaidAt is { } paidAt ? RefundWindow.Standard.ClosesAt(paidAt) : null;

    /// <summary>BIL-01: a pending enrollment gets an invoice for the course price.</summary>
    public static Invoice Issue(
        EnrollmentId enrollmentId, CourseId courseId, StudentId studentId, Money amount, DateTimeOffset now, PaymentWindow window) =>
        new(enrollmentId, courseId, studentId, amount, now, window);

    public bool IsOwnedBy(StudentId studentId) => StudentId == studentId;

    public bool IsOverdue(DateTimeOffset now) => Status == InvoiceStatus.Unpaid && now >= DueAt;

    /// <summary>
    /// Records the gateway's answer (BIL-03). Success → Paid; declined → Failed (closed).
    /// The answer is passed in: the domain never calls the gateway itself.
    /// </summary>
    public Result RecordPayment(PaymentOutcome outcome, DateTimeOffset now)
    {
        var payable = EnsurePayable(now);
        if (payable.IsFailure)
        {
            return payable;
        }

        _attempts.Add(PaymentAttempt.Record(Id, Amount, outcome, now));

        if (outcome.Succeeded)
        {
            Status = InvoiceStatus.Paid;
            PaidAt = now;
            Raise(new PaymentSucceededDomainEvent(Id, EnrollmentId, CourseId, StudentId, Amount)); // → BIL-06
        }
        else
        {
            Status = InvoiceStatus.Failed;
            ClosedAt = now;
            Raise(new PaymentFailedDomainEvent(Id, EnrollmentId, CourseId, StudentId, outcome.FailureReason)); // → BIL-08
        }

        return Result.Success();
    }

    /// <summary>Checks the invoice can be paid now, before calling the gateway.</summary>
    public Result EnsurePayable(DateTimeOffset now) =>
        Result.FirstFailureOrSuccess(
            CheckRule(new PaidInvoiceCannotBePaidAgainRule(Status)),            // BIL-02
            CheckRule(new ClosedInvoiceCannotBePaidRule(Status)),
            CheckRule(new PaymentMustBeWithinPaymentWindowRule(DueAt, now)));  // BIL-04

    /// <summary>BIL-04: an invoice still unpaid at its due time expires.</summary>
    public Result Expire(DateTimeOffset now)
    {
        if (!IsOverdue(now))
        {
            return InvoiceErrors.NotOverdue;
        }

        Status = InvoiceStatus.Expired;
        ClosedAt = now;
        Raise(new PaymentExpiredDomainEvent(Id, EnrollmentId, CourseId, StudentId)); // → BIL-08
        return Result.Success();
    }

    /// <summary>BIL-10: the enrollment was cancelled while unpaid. Returns false when there is nothing to cancel.</summary>
    public bool CancelIfUnpaid(DateTimeOffset now)
    {
        if (Status != InvoiceStatus.Unpaid)
        {
            return false;
        }

        Status = InvoiceStatus.Cancelled;
        ClosedAt = now;
        return true;
    }

    /// <summary>BIL-05: refund a paid invoice within 14 days of payment.</summary>
    public Result Refund(DateTimeOffset now)
    {
        var rules = Result.FirstFailureOrSuccess(
            CheckRule(new OnlyPaidInvoiceCanBeRefundedRule(Status)),
            CheckRule(new RefundMustBeWithinRefundWindowRule(PaidAt, now)));
        if (rules.IsFailure)
        {
            return rules;
        }

        Status = InvoiceStatus.Refunded;
        RefundedAt = now;
        Raise(new RefundCompletedDomainEvent(Id, EnrollmentId, CourseId, StudentId, Amount)); // → BIL-09
        return Result.Success();
    }
}

/// <summary>One call to the payment gateway. Entity inside <see cref="Invoice"/>; created only by the root.</summary>
internal sealed class PaymentAttempt : Entity<PaymentAttemptId>
{
    /// <summary>Required by EF Core.</summary>
    private PaymentAttempt()
    {
    }

    private PaymentAttempt(InvoiceId invoiceId, Money amount, PaymentOutcome outcome, DateTimeOffset now)
        : base(PaymentAttemptId.New())
    {
        InvoiceId = invoiceId;
        Amount = amount;
        Succeeded = outcome.Succeeded;
        GatewayReference = outcome.GatewayReference;
        FailureReason = outcome.FailureReason;
        AttemptedAt = now;
    }

    public InvoiceId InvoiceId { get; private set; }

    public Money Amount { get; private set; } = null!;

    public bool Succeeded { get; private set; }

    public string? GatewayReference { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTimeOffset AttemptedAt { get; private set; }

    internal static PaymentAttempt Record(InvoiceId invoiceId, Money amount, PaymentOutcome outcome, DateTimeOffset now) =>
        new(invoiceId, amount, outcome, now);
}

internal sealed record PaymentSucceededDomainEvent(
    InvoiceId InvoiceId, EnrollmentId EnrollmentId, CourseId CourseId, StudentId StudentId, Money Amount) : IDomainEvent;

internal sealed record PaymentFailedDomainEvent(
    InvoiceId InvoiceId, EnrollmentId EnrollmentId, CourseId CourseId, StudentId StudentId, string? Reason) : IDomainEvent;

internal sealed record PaymentExpiredDomainEvent(
    InvoiceId InvoiceId, EnrollmentId EnrollmentId, CourseId CourseId, StudentId StudentId) : IDomainEvent;

internal sealed record RefundCompletedDomainEvent(
    InvoiceId InvoiceId, EnrollmentId EnrollmentId, CourseId CourseId, StudentId StudentId, Money Amount) : IDomainEvent;

internal interface IInvoiceRepository
{
    Task<Invoice?> GetByIdAsync(InvoiceId id, CancellationToken cancellationToken);

    Task<Invoice?> GetByEnrollmentIdAsync(EnrollmentId enrollmentId, CancellationToken cancellationToken);

    /// <summary>Ids of unpaid invoices whose payment window has closed, oldest first.</summary>
    Task<IReadOnlyList<InvoiceId>> GetOverdueIdsAsync(DateTimeOffset now, int take, CancellationToken cancellationToken);

    void Add(Invoice invoice);
}
