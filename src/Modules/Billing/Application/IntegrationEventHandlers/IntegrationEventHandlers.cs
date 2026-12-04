using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Billing.Application.Abstractions;
using CourseHub.Modules.Billing.Domain.Invoices;
using CourseHub.Modules.Courses.IntegrationEvents;
using CourseHub.Modules.Enrollment.IntegrationEvents;

namespace CourseHub.Modules.Billing.Application.IntegrationEventHandlers;

// Anti-corruption layer: other contexts' events, translated into Billing's own language. All idempotent.

/// <summary>Keeps the local price list up to date (used for BIL-01).</summary>
internal sealed class CoursePriceHandler(ICoursePriceList prices)
    : IIntegrationEventHandler<CoursePublished>, IIntegrationEventHandler<CourseDetailsChanged>
{
    public Task HandleAsync(CoursePublished integrationEvent, CancellationToken cancellationToken) =>
        prices.SaveAsync(integrationEvent.CourseId, integrationEvent.Price, cancellationToken);

    public Task HandleAsync(CourseDetailsChanged integrationEvent, CancellationToken cancellationToken) =>
        prices.SaveAsync(integrationEvent.CourseId, integrationEvent.Price, cancellationToken);
}

/// <summary>BIL-01, BIL-11: a pending enrollment (new or promoted) gets an invoice with a fresh 30-minute window.</summary>
internal sealed class EnrollmentCreatedHandler(
    IInvoiceRepository invoices,
    ICoursePriceList prices,
    IBillingSettings settings,
    IBillingUnitOfWork unitOfWork,
    TimeProvider clock) : IIntegrationEventHandler<EnrollmentCreated>
{
    public async Task HandleAsync(EnrollmentCreated integrationEvent, CancellationToken cancellationToken)
    {
        var enrollmentId = new EnrollmentId(integrationEvent.EnrollmentId);
        if (await invoices.GetByEnrollmentIdAsync(enrollmentId, cancellationToken) is not null)
        {
            return; // already issued
        }

        // The price arrives through CoursePublished; if it is not here yet, throwing makes the inbox retry later.
        var price = await prices.FindAsync(integrationEvent.CourseId, cancellationToken)
            ?? throw new InvalidOperationException($"No price known yet for course {integrationEvent.CourseId}.");

        var amount = Money.Create(price);
        if (amount.IsFailure)
        {
            throw new InvalidOperationException(amount.Error.Description);
        }

        invoices.Add(Invoice.Issue(
            enrollmentId,
            new CourseId(integrationEvent.CourseId),
            new StudentId(integrationEvent.StudentId),
            amount.Value,
            clock.GetUtcNow(),
            settings.PaymentWindow));

        var saved = await unitOfWork.CommitAsync(cancellationToken);
        if (saved.IsFailure)
        {
            throw new InvalidOperationException(saved.Error.Description);
        }
    }
}

/// <summary>BIL-10: an enrollment cancelled while its invoice is unpaid cancels the invoice.</summary>
internal sealed class EnrollmentCancelledHandler(IInvoiceRepository invoices, IBillingUnitOfWork unitOfWork, TimeProvider clock)
    : IIntegrationEventHandler<EnrollmentCancelled>
{
    public async Task HandleAsync(EnrollmentCancelled integrationEvent, CancellationToken cancellationToken)
    {
        var invoice = await invoices.GetByEnrollmentIdAsync(new EnrollmentId(integrationEvent.EnrollmentId), cancellationToken);

        // No invoice (not issued yet, or never) or already closed: nothing to do.
        if (invoice is null || !invoice.CancelIfUnpaid(clock.GetUtcNow()))
        {
            return;
        }

        var saved = await unitOfWork.CommitAsync(cancellationToken);
        if (saved.IsFailure)
        {
            throw new InvalidOperationException(saved.Error.Description);
        }
    }
}
