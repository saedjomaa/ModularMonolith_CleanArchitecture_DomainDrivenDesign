using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CourseHub.BuildingBlocks.Infrastructure.Messaging;

/*
 Runs in the background for every module that publishes events (about once per second):
 reads unprocessed outbox messages, copies each one into the inbox of every module subscribed to that event type, then marks it processed.
 If copying to a module fails: it increments the attempts, stores the error and retries on the next cycle.
 (Modules that already received the message ignore the duplicate.)
 */
/// <summary>
/// Background delivery for one module's outbox: copies each pending message into the inbox of every
/// subscribing module, then marks it processed. Failures are retried up to <see cref="MessagingOptions.MaxAttempts"/>.
/// </summary>
internal sealed class OutboxProcessor<TContext>(
    IServiceScopeFactory scopeFactory,
    IEnumerable<IInboxWriter> inboxes,
    IOptions<MessagingOptions> options,
    TimeProvider clock,
    ILogger<OutboxProcessor<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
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
                logger.LogError(ex, "Outbox processing failed for {Context}", typeof(TContext).Name);
            }
        }
    }

    internal async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();
        var settings = options.Value;

        var messages = await db.Set<OutboxMessage>()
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
                foreach (var inbox in inboxes.Where(i => i.Subscribes(message.Type)))
                {
                    await inbox.WriteAsync(message, cancellationToken);
                }

                message.ProcessedAt = clock.GetUtcNow();
                message.Error = null;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                message.Attempts++;
                message.Error = MessagingOptions.Truncate(ex);
                logger.LogWarning(ex, "Delivering outbox message {MessageId} ({Type}) failed, attempt {Attempt}",
                    message.Id, message.Type, message.Attempts);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
