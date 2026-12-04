using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.BuildingBlocks.Infrastructure;
using CourseHub.BuildingBlocks.Infrastructure.Messaging;
using CourseHub.BuildingBlocks.Infrastructure.Persistence;
using CourseHub.Modules.Notifications.Application.Messages;
using CourseHub.Modules.Notifications.Domain.Messages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CourseHub.Modules.Notifications.Infrastructure;

public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services, IConfiguration configuration)
    {
        // Consumes only: no outbox.
        services.AddModuleDbContext<NotificationsDbContext>(configuration, NotificationsDbContext.Schema, publishesEvents: false);
        services.AddInbox<NotificationsDbContext>(typeof(GetMyMessagesQuery).Assembly);

        services.AddScoped<IMessageRepository, MessageRepository>();
        services.AddScoped<INotificationsUnitOfWork, NotificationsUnitOfWork>();
        services.AddScoped<INotificationsDirectory, NotificationsDirectory>();
        services.AddSingleton<IMessageSender, FakeMessageSender>();

        services.AddHandlersFrom(typeof(GetMyMessagesQuery).Assembly, typeof(NotificationsModule).Assembly);
        return services;
    }
}

internal sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public const string Schema = "notifications";

    public DbSet<Message> Messages => Set<Message>();

    public DbSet<RecipientReadModel> Recipients => Set<RecipientReadModel>();

    public DbSet<CourseTitleReadModel> CourseTitles => Set<CourseTitleReadModel>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationsDbContext).Assembly);
        modelBuilder.AddInbox();
    }
}

internal sealed class RecipientReadModel
{
    public Guid UserId { get; set; }

    public required string FullName { get; set; }

    public required string Email { get; set; }
}

internal sealed class CourseTitleReadModel
{
    public Guid CourseId { get; set; }

    public required string Title { get; set; }
}

internal sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("MessageLog");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).HasConversion(id => id.Value, value => new MessageId(value)).ValueGeneratedNever();
        builder.Property(m => m.EnrollmentId).HasConversion(id => id.Value, value => new EnrollmentId(value));
        builder.Property(m => m.Kind).HasConversion<string>().HasMaxLength(30);

        // Multi-value value objects are stored as columns of the same table (EF "complex properties").
        builder.ComplexProperty(m => m.Recipient, recipient =>
        {
            recipient.Property(r => r.UserId).HasColumnName("RecipientId");
            recipient.Property(r => r.FullName).HasColumnName("RecipientName").HasMaxLength(200);
            recipient.Property(r => r.Email).HasColumnName("RecipientEmail").HasMaxLength(256);
        });

        builder.ComplexProperty(m => m.Content, content =>
        {
            content.Property(c => c.Subject).HasColumnName("Subject").HasMaxLength(MessageContent.SubjectMaxLength);
            content.Property(c => c.Body).HasColumnName("Body").HasMaxLength(MessageContent.BodyMaxLength);
        });

        builder.HasIndex(m => new { m.EnrollmentId, m.Kind }).IsUnique(); // one message per enrollment and kind
        builder.Ignore(m => m.DomainEvents);
    }
}

internal sealed class RecipientReadModelConfiguration : IEntityTypeConfiguration<RecipientReadModel>
{
    public void Configure(EntityTypeBuilder<RecipientReadModel> builder)
    {
        builder.ToTable("Recipients");
        builder.HasKey(r => r.UserId);
        builder.Property(r => r.UserId).ValueGeneratedNever();
        builder.Property(r => r.FullName).HasMaxLength(200);
        builder.Property(r => r.Email).HasMaxLength(256);
    }
}

internal sealed class CourseTitleReadModelConfiguration : IEntityTypeConfiguration<CourseTitleReadModel>
{
    public void Configure(EntityTypeBuilder<CourseTitleReadModel> builder)
    {
        builder.ToTable("CourseTitles");
        builder.HasKey(c => c.CourseId);
        builder.Property(c => c.CourseId).ValueGeneratedNever();
        builder.Property(c => c.Title).HasMaxLength(200);
    }
}

internal sealed class MessageRepository(NotificationsDbContext db) : IMessageRepository
{
    public Task<bool> ExistsAsync(EnrollmentId enrollmentId, MessageKind kind, CancellationToken cancellationToken) =>
        db.Messages.AnyAsync(m => m.EnrollmentId == enrollmentId && m.Kind == kind, cancellationToken);

    public void Add(Message message) => db.Messages.Add(message);
}

internal sealed class NotificationsUnitOfWork(NotificationsDbContext db) : UnitOfWork<NotificationsDbContext>(db), INotificationsUnitOfWork;

internal sealed class NotificationsDirectory(NotificationsDbContext db) : INotificationsDirectory
{
    public async Task SaveRecipientAsync(Recipient recipient, CancellationToken cancellationToken)
    {
        var row = await db.Recipients.FindAsync([recipient.UserId], cancellationToken);
        if (row is null)
        {
            db.Recipients.Add(new RecipientReadModel { UserId = recipient.UserId, FullName = recipient.FullName, Email = recipient.Email });
        }
        else
        {
            row.FullName = recipient.FullName;
            row.Email = recipient.Email;
        }

        await SaveIgnoringDuplicateAsync(cancellationToken);
    }

    public async Task<Recipient?> FindRecipientAsync(Guid userId, CancellationToken cancellationToken)
    {
        var row = await db.Recipients.AsNoTracking().FirstOrDefaultAsync(r => r.UserId == userId, cancellationToken);
        return row is null ? null : new Recipient(row.UserId, row.FullName, row.Email);
    }

    public async Task SaveCourseTitleAsync(Guid courseId, string title, CancellationToken cancellationToken)
    {
        var row = await db.CourseTitles.FindAsync([courseId], cancellationToken);
        if (row is null)
        {
            db.CourseTitles.Add(new CourseTitleReadModel { CourseId = courseId, Title = title });
        }
        else
        {
            row.Title = title;
        }

        await SaveIgnoringDuplicateAsync(cancellationToken);
    }

    public async Task<string?> FindCourseTitleAsync(Guid courseId, CancellationToken cancellationToken) =>
        (await db.CourseTitles.AsNoTracking().FirstOrDefaultAsync(c => c.CourseId == courseId, cancellationToken))?.Title;

    private async Task SaveIgnoringDuplicateAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Saved concurrently by a duplicate delivery.
        }
    }
}

/// <summary>ADAPTER for <see cref="IMessageSender"/> (NTF-03): no real email, it only logs.</summary>
internal sealed partial class FakeMessageSender(ILogger<FakeMessageSender> logger) : IMessageSender
{
    public Task SendAsync(string toEmail, MessageContent content, CancellationToken cancellationToken)
    {
        LogSent(toEmail, content.Subject);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Fake email to {Email}: {Subject}")]
    private partial void LogSent(string email, string subject);
}

internal sealed class GetMyMessagesQueryHandler(NotificationsDbContext db) : IQueryHandler<GetMyMessagesQuery, IReadOnlyList<MessageDto>>
{
    public async Task<Result<IReadOnlyList<MessageDto>>> HandleAsync(GetMyMessagesQuery query, CancellationToken cancellationToken)
    {
        var messages = await db.Messages
            .AsNoTracking()
            .Where(m => m.Recipient.UserId == query.UserId)
            .OrderByDescending(m => m.SentAt)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<MessageDto>>([.. messages.Select(m => new MessageDto(
            m.Id.Value, m.Kind.ToString(), m.Content.Subject, m.Content.Body, m.EnrollmentId.Value, m.SentAt))]);
    }
}
