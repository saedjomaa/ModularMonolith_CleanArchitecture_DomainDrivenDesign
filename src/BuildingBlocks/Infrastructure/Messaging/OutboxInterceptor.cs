using CourseHub.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CourseHub.BuildingBlocks.Infrastructure.Messaging;

/*
 Runs automatically on every SaveChanges of the module's DbContext, before anything is written to the database:
 1) Finds every aggregate in the ChangeTracker that has domain events.
 2) Turns each event into an integration event through the module's mapper.
 3) Adds an OutboxMessage row to the same DbContext, so it is saved in the same transaction as the business changes.
 Result: either the change and the event are saved together, or neither is. No events are lost.
 */
/// <summary>
/// On every SaveChanges of <typeparamref name="TContext"/>, turns the tracked aggregates' domain events
/// into <see cref="OutboxMessage"/> rows, saved in the <b>same transaction</b> as the business changes.
/// </summary>
public sealed class OutboxInterceptor<TContext>(IDomainEventMapper<TContext> mapper, TimeProvider clock) : SaveChangesInterceptor
    where TContext : DbContext
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        WriteOutboxMessages(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        WriteOutboxMessages(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void WriteOutboxMessages(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var aggregates = context.ChangeTracker
            .Entries<IHasDomainEvents>()
            .Select(entry => entry.Entity)
            .Where(aggregate => aggregate.DomainEvents.Count > 0)
            .ToList();

        foreach (var aggregate in aggregates)
        {
            foreach (var domainEvent in aggregate.DomainEvents)
            {
                var id = Guid.CreateVersion7();
                var now = clock.GetUtcNow();

                if (mapper.Map(domainEvent, id, now) is not { } integrationEvent)
                {
                    continue; // stays inside the module
                }

                var (type, content) = IntegrationEventSerializer.Serialize(integrationEvent);
                context.Set<OutboxMessage>().Add(new OutboxMessage { Id = id, Type = type, Content = content, OccurredAt = now });
            }

            aggregate.ClearDomainEvents();
        }
    }
}
