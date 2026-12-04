using CourseHub.BuildingBlocks.Application.Persistence;
using CourseHub.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;

namespace CourseHub.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// EF Core implementation of <see cref="IUnitOfWork"/> for one module's DbContext.
/// <c>SaveChanges</c> runs the module's <c>OutboxInterceptor</c>, which turns the aggregates' domain events
/// into outbox rows, so business changes and events are written in <b>one transaction</b>.
/// </summary>
public abstract class UnitOfWork<TContext> : IUnitOfWork
    where TContext : DbContext
{
    protected UnitOfWork(TContext context) => Context = context;

    protected TContext Context { get; }

    public async Task<Result> CommitAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Optimistic concurrency (rowversion): another request changed the same aggregate first.
            Context.ChangeTracker.Clear();
            return ApplicationErrors.ConcurrencyConflict;
        }
    }
}
