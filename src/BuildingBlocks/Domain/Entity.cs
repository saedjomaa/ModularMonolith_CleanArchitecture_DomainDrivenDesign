namespace CourseHub.BuildingBlocks.Domain;

/// <summary>
/// DDD <b>entity</b>: an object defined by its <b>identity</b>, not by its values.
/// Two entities are equal when they have the same type and id, even if their other data differ.
/// (Compare with a value object, which is equal when its values are equal.)
/// </summary>
public abstract class Entity<TId> : IEquatable<Entity<TId>>
    where TId : notnull
{
    protected Entity(TId id) => Id = id;

    /// <summary>Required by EF Core.</summary>
    protected Entity()
    {
        Id = default!;
    }

    public TId Id { get; protected init; }

    /// <summary>
    /// Checks a business rule. A broken rule returns a failed <see cref="Result"/> carrying the rule's error;
    /// rules are expected business outcomes, so they are not exceptions.
    /// </summary>
    protected static Result CheckRule(IBusinessRule rule) =>
        rule.IsBroken() ? Result.Failure(rule.Error) : Result.Success();

    public bool Equals(Entity<TId>? other) =>
        other is not null && other.GetType() == GetType() && EqualityComparer<TId>.Default.Equals(Id, other.Id);

    public override bool Equals(object? obj) => obj is Entity<TId> other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
