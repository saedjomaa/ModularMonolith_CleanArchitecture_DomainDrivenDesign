namespace CourseHub.BuildingBlocks.Domain;

/// <summary>
/// DDD <b>aggregate root</b>: the only entry point to a cluster of objects that must stay consistent together
/// (a <i>consistency boundary</i>). Code outside the aggregate holds a reference to the root only, and changes
/// the cluster only through the root's methods, so every invariant is checked in one place.
/// <para>
/// The root also collects <b>domain events</b> ("something happened in my model") raised by its methods.
/// On save, the module's unit of work turns them into integration events in the outbox, in the same transaction.
/// </para>
/// </summary>
public abstract class AggregateRoot<TId> : Entity<TId>, IHasDomainEvents
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(TId id)
        : base(id)
    {
    }

    /// <summary>Required by EF Core.</summary>
    protected AggregateRoot()
    {
    }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
}

/// <summary>
/// Non-generic view of an aggregate's domain events, so infrastructure can find every aggregate
/// in the change tracker whatever its id type.
/// </summary>
public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
