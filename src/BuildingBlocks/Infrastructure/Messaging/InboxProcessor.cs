using System.Reflection;
using System.Runtime.ExceptionServices;
using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CourseHub.BuildingBlocks.Infrastructure.Messaging;

/*
 Runs in the background for every module that consumes events (about once per second):
 reads unprocessed inbox messages and calls only this module's handlers (IIntegrationEventHandler<T>),
 each message in its own scope. On success it marks the message processed; on failure it increments the attempts, stores the error and retries later.
 This replaces the old InMemoryEventBus: a handler failing here never affects the publishing module's request.
 */
/// <summary>
/// Background processing of one module's inbox: runs <b>that module's</b> <see cref="IIntegrationEventHandler{TEvent}"/>s
/// for each pending message (one DI scope per message). Failures are retried; a handler failure never affects
/// the publishing module's request. Handlers must be idempotent (a message may run again after a crash).
/// </summary>
internal sealed class InboxProcessor<TContext>(
    IServiceScopeFactory scopeFactory,
    IOptions<MessagingOptions> options,
    TimeProvider clock,
    ILogger<InboxProcessor<TContext>> logger,
    Assembly moduleAssembly) : BackgroundService
    where TContext : DbContext
{
    private static readonly MethodInfo InvokeMethod =
        typeof(InboxProcessor<TContext>).GetMethod(nameof(InvokeHandlerAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.PollingInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Inbox processing failed for {Context}", typeof(TContext).Name);
            }
        }
    }

    internal async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();
        var settings = options.Value;

        var messages = await db.Set<InboxMessage>()
            .Where(m => m.ProcessedAt == null && m.Attempts < settings.MaxAttempts)
            .OrderBy(m => m.OccurredAt)
            .Take(settings.BatchSize)
            .ToListAsync(cancellationToken);

        if (messages.Count == 0)
        {
            return;
        }

        foreach (var message in messages)
        {
            try
            {
                var integrationEvent = IntegrationEventSerializer.Deserialize(message.Type, message.Content);
                await DispatchAsync(integrationEvent, cancellationToken);

                message.ProcessedAt = clock.GetUtcNow();
                message.Error = null;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                message.Attempts++;
                message.Error = MessagingOptions.Truncate(ex);
                logger.LogWarning(ex, "Handling inbox message {MessageId} ({Type}) failed, attempt {Attempt}",
                    message.Id, message.Type, message.Attempts);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task DispatchAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        // A fresh scope per message, so a failing handler can't leave tracked changes for the next one.
        await using var handlerScope = scopeFactory.CreateAsyncScope();

        var eventType = integrationEvent.GetType();
        var handlerType = typeof(IIntegrationEventHandler<>).MakeGenericType(eventType);

        // Handlers are registered globally; run only this module's ones.
        var handlers = handlerScope.ServiceProvider.GetServices(handlerType)
            .Where(handler => handler is not null && handler.GetType().Assembly == moduleAssembly);

        foreach (var handler in handlers)
        {
            try
            {
                await (Task)InvokeMethod.MakeGenericMethod(eventType).Invoke(null, [handler, integrationEvent, cancellationToken])!;
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            }
        }
    }

    private static Task InvokeHandlerAsync<TEvent>(object handler, IIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent =>
        ((IIntegrationEventHandler<TEvent>)handler).HandleAsync((TEvent)integrationEvent, cancellationToken);
}
