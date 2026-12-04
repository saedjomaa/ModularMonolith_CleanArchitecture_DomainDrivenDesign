using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.BuildingBlocks.Infrastructure;
using CourseHub.BuildingBlocks.Infrastructure.Messaging;
using CourseHub.Modules.Billing.Application.Abstractions;
using CourseHub.Modules.Billing.Application.Invoices;
using CourseHub.Modules.Billing.Domain.Invoices;
using CourseHub.Modules.Billing.Infrastructure.Payments;
using CourseHub.Modules.Billing.Infrastructure.Persistence;
using CourseHub.Modules.Billing.IntegrationEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CourseHub.Modules.Billing.Infrastructure;

public static class BillingModule
{
    public static IServiceCollection AddBillingModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<BillingDbContext>(configuration, BillingDbContext.Schema, publishesEvents: true);
        services.AddOutbox<BillingDbContext, BillingDomainEventMapper>();
        services.AddInbox<BillingDbContext>(typeof(PayInvoiceCommand).Assembly);

        services.AddOptions<BillingOptions>().BindConfiguration(BillingOptions.SectionName);
        services.AddSingleton<IBillingSettings>(sp => sp.GetRequiredService<IOptions<BillingOptions>>().Value);
        services.AddSingleton<IPaymentGateway, FakePaymentGateway>();
        services.AddHostedService<PaymentTimeoutWorker>();

        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IBillingUnitOfWork, BillingUnitOfWork>();
        services.AddScoped<ICoursePriceList, CoursePriceList>();

        services.AddHandlersFrom(typeof(PayInvoiceCommand).Assembly, typeof(BillingModule).Assembly);
        return services;
    }
}

internal sealed class BillingDomainEventMapper : IDomainEventMapper<BillingDbContext>
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent, Guid eventId, DateTimeOffset occurredAt) => domainEvent switch
    {
        PaymentSucceededDomainEvent e => new PaymentSucceeded(
            eventId, occurredAt, e.InvoiceId.Value, e.EnrollmentId.Value, e.CourseId.Value, e.StudentId.Value, e.Amount.Amount),
        PaymentFailedDomainEvent e => new PaymentFailed(
            eventId, occurredAt, e.InvoiceId.Value, e.EnrollmentId.Value, e.CourseId.Value, e.StudentId.Value, e.Reason),
        PaymentExpiredDomainEvent e => new PaymentExpired(
            eventId, occurredAt, e.InvoiceId.Value, e.EnrollmentId.Value, e.CourseId.Value, e.StudentId.Value),
        RefundCompletedDomainEvent e => new RefundCompleted(
            eventId, occurredAt, e.InvoiceId.Value, e.EnrollmentId.Value, e.CourseId.Value, e.StudentId.Value, e.Amount.Amount),
        _ => null
    };
}
