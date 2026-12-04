namespace CourseHub.BuildingBlocks.Application.IntegrationEvents;

/// <summary>
/// An event one bounded context publishes for the others: its <b>published language</b>.
/// Declared as a public <c>sealed record</c> in the publisher's <c>IntegrationEvents</c> project.
/// It must stay stable: consumers depend on its shape, never on the publisher's domain model.
/// </summary>
public interface IIntegrationEvent
{
    Guid EventId { get; }

    DateTimeOffset OccurredAt { get; }
}

/// <summary>
/// A consumer's reaction to another context's event. Lives in the consumer's
/// <c>Application/IntegrationEventHandlers</c> and acts as its <b>anti-corruption layer</b>: it translates the
/// event into the consumer's own language, then runs the consumer's own logic.
/// <para>Must be <b>idempotent</b>: the same message may be delivered twice. Signal failure by throwing (the inbox retries).</para>
/// </summary>
public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}
