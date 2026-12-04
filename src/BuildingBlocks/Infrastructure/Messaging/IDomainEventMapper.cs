using CourseHub.BuildingBlocks.Domain;
using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using Microsoft.EntityFrameworkCore;

namespace CourseHub.BuildingBlocks.Infrastructure.Messaging;

/*
 Each module writes one mapper that decides which (internal) domain event becomes which integration event (in its IntegrationEvents project).
 An event mapped to null stays inside the module and is not published.
 */
/// <summary>
/// A module's mapping from its domain events (internal) to its integration events (IntegrationEvents project).
/// Return null for domain events that should not leave the module.
/// </summary>
/// <typeparam name="TContext">The module's DbContext; it ties the mapper to that module's outbox.</typeparam>
public interface IDomainEventMapper<TContext>
    where TContext : DbContext
{
    IIntegrationEvent? Map(IDomainEvent domainEvent, Guid eventId, DateTimeOffset occurredAt);
}
