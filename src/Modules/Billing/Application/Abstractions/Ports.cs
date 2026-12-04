using CourseHub.BuildingBlocks.Application.Persistence;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Billing.Domain.Invoices;

namespace CourseHub.Modules.Billing.Application.Abstractions;

internal interface IBillingUnitOfWork : IUnitOfWork;

/// <summary>PORT to the payment provider (BIL-07). The adapter is a fake gateway in Infrastructure.</summary>
internal interface IPaymentGateway
{
    Task<PaymentOutcome> ChargeAsync(InvoiceId idempotencyKey, Money amount, bool simulateFailure, CancellationToken cancellationToken);
}

/// <summary>
/// Local copy of course prices, fed by the Courses context's events. Billing never asks Courses synchronously:
/// it keeps what it needs, so it works even if Courses changes its model.
/// </summary>
internal interface ICoursePriceList
{
    Task SaveAsync(Guid courseId, decimal price, CancellationToken cancellationToken);

    Task<decimal?> FindAsync(Guid courseId, CancellationToken cancellationToken);
}

internal interface IBillingSettings
{
    PaymentWindow PaymentWindow { get; }
}
