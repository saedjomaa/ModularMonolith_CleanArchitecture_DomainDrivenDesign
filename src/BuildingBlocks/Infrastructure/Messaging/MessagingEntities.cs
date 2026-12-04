using Microsoft.EntityFrameworkCore;

namespace CourseHub.BuildingBlocks.Infrastructure.Messaging;

/*
 Outbox and inbox messages, stored in each module's own schema (e.g. enrollment.OutboxMessages).
 - OutboxMessage: an event the module published, written in the same transaction as its business changes.
 - InboxMessage: an event that reached the module from another module, waiting for its handlers.
 The inbox Id equals the outbox Id, so if the same event arrives twice the second copy is ignored (idempotency).
 */

/// <summary>An integration event written by a module in the same transaction as its business changes.</summary>
public sealed class OutboxMessage
{
    public Guid Id { get; init; }

    /// <summary>"Namespace.TypeName, AssemblyName" of the integration event.</summary>
    public required string Type { get; init; }

    /// <summary>The event serialized as JSON.</summary>
    public required string Content { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    /// <summary>When it was delivered to every subscribing module's inbox; null while pending.</summary>
    public DateTimeOffset? ProcessedAt { get; set; }

    public int Attempts { get; set; }

    public string? Error { get; set; }
}

/// <summary>
/// An integration event received by a module. <see cref="Id"/> equals the outbox message id,
/// so a duplicate delivery is ignored.
/// </summary>
public sealed class InboxMessage
{
    public Guid Id { get; init; }

    public required string Type { get; init; }

    public required string Content { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    public DateTimeOffset ReceivedAt { get; init; }

    /// <summary>When the module's handlers finished successfully; null while pending.</summary>
    public DateTimeOffset? ProcessedAt { get; set; }

    public int Attempts { get; set; }

    public string? Error { get; set; }
}

public static class MessagingModelBuilderExtensions
{
    public const int ErrorMaxLength = 2000;

    /*
     Each module adds only the tables it uses, matching its service registration:
     - publishes and consumes (Enrollment, Billing): AddOutboxAndInbox()
     - publishes only (Courses):                     AddOutbox()
     - consumes only (Notifications):                AddInbox()
     */

    /// <summary>Adds the OutboxMessages and InboxMessages tables to the module's (default) schema.</summary>
    public static ModelBuilder AddOutboxAndInbox(this ModelBuilder modelBuilder) =>
        modelBuilder.AddOutbox().AddInbox();

    /// <summary>
    /// Adds only the OutboxMessages table: for a module that publishes events but consumes none (e.g. Courses).
    /// </summary>
    public static ModelBuilder AddOutbox(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(builder =>
        {
            builder.ToTable("OutboxMessages");
            builder.HasKey(m => m.Id);
            builder.Property(m => m.Id).ValueGeneratedNever();
            builder.Property(m => m.Type).HasMaxLength(500).IsRequired();
            builder.Property(m => m.Content).IsRequired();
            builder.Property(m => m.Error).HasMaxLength(ErrorMaxLength);
            builder.HasIndex(m => new { m.ProcessedAt, m.OccurredAt });
        });

        return modelBuilder;
    }

    /// <summary>
    /// Adds only the InboxMessages table: for a module that consumes events but publishes none (e.g. Notifications).
    /// </summary>
    public static ModelBuilder AddInbox(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InboxMessage>(builder =>
        {
            builder.ToTable("InboxMessages");
            builder.HasKey(m => m.Id);
            builder.Property(m => m.Id).ValueGeneratedNever();
            builder.Property(m => m.Type).HasMaxLength(500).IsRequired();
            builder.Property(m => m.Content).IsRequired();
            builder.Property(m => m.Error).HasMaxLength(ErrorMaxLength);
            builder.HasIndex(m => new { m.ProcessedAt, m.OccurredAt });
        });

        return modelBuilder;
    }
}
