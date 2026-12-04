using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CourseHub.BuildingBlocks.Infrastructure.Messaging;

/// <summary>Delivers outbox messages into one module's inbox. One instance per subscribing module.</summary>
public interface IInboxWriter
{
    /// <summary>Does this module have a handler for this event type?</summary>
    bool Subscribes(string messageType);

    /// <summary>Stores the message in the module's inbox. A message already there is ignored (idempotent).</summary>
    Task WriteAsync(OutboxMessage message, CancellationToken cancellationToken);
}

internal sealed class InboxWriter<TContext>(
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    IReadOnlySet<string> subscribedTypes) : IInboxWriter
    where TContext : DbContext
{
    public bool Subscribes(string messageType) => subscribedTypes.Contains(messageType);

    public async Task WriteAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();

        if (await db.Set<InboxMessage>().AnyAsync(m => m.Id == message.Id, cancellationToken))
        {
            return; // already delivered (e.g. the outbox retried after a partial failure)
        }

        db.Set<InboxMessage>().Add(new InboxMessage
        {
            Id = message.Id,
            Type = message.Type,
            Content = message.Content,
            OccurredAt = message.OccurredAt,
            ReceivedAt = clock.GetUtcNow()
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Delivered concurrently by another attempt: same id, already stored. Nothing to do.
        }
    }
}
