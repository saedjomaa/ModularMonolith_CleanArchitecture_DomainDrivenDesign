using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.BuildingBlocks.Infrastructure;
using CourseHub.BuildingBlocks.Infrastructure.Messaging;
using CourseHub.Modules.Courses.Application.Courses;
using CourseHub.Modules.Courses.Domain.Courses;
using CourseHub.Modules.Courses.Infrastructure.Persistence;
using CourseHub.Modules.Courses.IntegrationEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CourseHub.Modules.Courses.Infrastructure;

public static class CoursesModule
{
    public static IServiceCollection AddCoursesModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<CoursesDbContext>(configuration, CoursesDbContext.Schema, publishesEvents: true);
        services.AddOutbox<CoursesDbContext, CoursesDomainEventMapper>();

        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<ICoursesUnitOfWork, CoursesUnitOfWork>();

        services.AddHandlersFrom(typeof(CreateCourseCommand).Assembly, typeof(CoursesModule).Assembly);
        return services;
    }
}

internal sealed class CoursesDomainEventMapper : IDomainEventMapper<CoursesDbContext>
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent, Guid eventId, DateTimeOffset occurredAt) => domainEvent switch
    {
        CoursePublishedDomainEvent e => new CoursePublished(
            eventId, occurredAt, e.CourseId.Value, e.InstructorId.Value, e.Title.Value, e.Price.Amount, e.Capacity.Value),
        CourseDetailsChangedDomainEvent e => new CourseDetailsChanged(
            eventId, occurredAt, e.CourseId.Value, e.Title.Value, e.Price.Amount, e.Capacity.Value),
        _ => null
    };
}
