using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.BuildingBlocks.Application.Persistence;

/// <summary>
/// Saves everything a use case changed — the aggregate and the integration events it produced (outbox) —
/// in <b>one transaction</b>. Repositories only add and load; they never save.
/// Each module defines its own interface deriving from this one (e.g. <c>ICoursesUnitOfWork</c>),
/// because each module has its own database context.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Fails with <see cref="ApplicationErrors.ConcurrencyConflict"/> when another request changed the same aggregate.</summary>
    Task<Result> CommitAsync(CancellationToken cancellationToken);
}

public static class ApplicationErrors
{
    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Concurrency.Conflict", "The data was changed by another request at the same time. Please try again.");
}
