using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.BuildingBlocks.Application.Messaging;

/*
 CQRS: a use case is either a COMMAND (changes state, goes through the domain model)
 or a QUERY (reads only, skips the domain model and projects data straight to a DTO).

 Command handler shape (always the same):
   1. load the aggregate through its repository
   2. call ONE domain method (the rules live there)
   3. commit the unit of work
   4. return the Result
*/

/// <summary>A use case that changes state and returns no value.</summary>
public interface ICommand;

/// <summary>A use case that changes state and returns a value (e.g. the new id).</summary>
public interface ICommand<TResponse>;

/// <summary>A use case that only reads.</summary>
public interface IQuery<TResponse>;

public interface ICommandHandler<in TCommand>
    where TCommand : ICommand
{
    Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

/// <summary>
/// Declared in Application, implemented in Infrastructure: a query needs the database (EF Core),
/// and Application must not depend on it.
/// </summary>
public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
