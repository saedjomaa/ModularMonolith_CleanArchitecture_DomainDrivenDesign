using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.BuildingBlocks.Infrastructure;
using CourseHub.BuildingBlocks.Infrastructure.Messaging;
using CourseHub.Modules.Enrollment.Application.IntegrationEventHandlers;
using CourseHub.Modules.Enrollment.Application.Seats;
using CourseHub.Modules.Enrollment.Domain.Seats;
using CourseHub.Modules.Enrollment.Infrastructure.Persistence;
using CourseHub.Modules.Enrollment.IntegrationEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CourseHub.Modules.Enrollment.Infrastructure;

public static class EnrollmentModule
{
    public static IServiceCollection AddEnrollmentModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<EnrollmentDbContext>(configuration, EnrollmentDbContext.Schema, publishesEvents: true);
        services.AddOutbox<EnrollmentDbContext, EnrollmentDomainEventMapper>();
        services.AddInbox<EnrollmentDbContext>(typeof(EnrollInCourseCommand).Assembly); // handlers live in Application

        services.AddScoped<ICourseSeatsRepository, CourseSeatsRepository>();
        services.AddScoped<IEnrollmentUnitOfWork, EnrollmentUnitOfWork>();
        services.AddScoped<IStudentDirectory, StudentDirectory>();

        services.AddHandlersFrom(typeof(EnrollInCourseCommand).Assembly, typeof(EnrollmentModule).Assembly);
        return services;
    }
}

internal sealed class EnrollmentDomainEventMapper : IDomainEventMapper<EnrollmentDbContext>
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent, Guid eventId, DateTimeOffset occurredAt) => domainEvent switch
    {
        EnrollmentCreatedDomainEvent e => new EnrollmentCreated(
            eventId, occurredAt, e.EnrollmentId.Value, e.CourseId.Value, e.StudentId.Value, e.PromotedFromWaitlist),
        EnrollmentConfirmedDomainEvent e => new EnrollmentConfirmed(
            eventId, occurredAt, e.EnrollmentId.Value, e.CourseId.Value, e.StudentId.Value),
        EnrollmentCancelledDomainEvent e => new EnrollmentCancelled(
            eventId, occurredAt, e.EnrollmentId.Value, e.CourseId.Value, e.StudentId.Value, ToPublished(e.Reason)),
        _ => null
    };

    // Our enum is internal; the published language uses stable strings.
    private static string ToPublished(CancellationReason reason) => reason switch
    {
        CancellationReason.StudentCancelled => CancellationReasons.StudentCancelled,
        CancellationReason.PaymentFailed => CancellationReasons.PaymentFailed,
        CancellationReason.PaymentExpired => CancellationReasons.PaymentExpired,
        CancellationReason.Refunded => CancellationReasons.Refunded,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null)
    };
}
