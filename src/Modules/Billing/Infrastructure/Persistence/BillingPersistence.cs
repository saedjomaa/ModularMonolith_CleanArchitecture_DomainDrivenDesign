using CourseHub.BuildingBlocks.Domain;
using CourseHub.BuildingBlocks.Infrastructure.Messaging;
using CourseHub.BuildingBlocks.Infrastructure.Persistence;
using CourseHub.Modules.Billing.Application.Abstractions;
using CourseHub.Modules.Billing.Domain.Invoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CourseHub.Modules.Billing.Infrastructure.Persistence;

internal sealed class BillingDbContext(DbContextOptions<BillingDbContext> options) : DbContext(options)
{
    public const string Schema = "billing";

    public DbSet<Invoice> Invoices => Set<Invoice>();

    /// <summary>Local read model fed by the Courses context's events.</summary>
    public DbSet<CoursePriceReadModel> CoursePrices => Set<CoursePriceReadModel>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BillingDbContext).Assembly);
        modelBuilder.AddOutboxAndInbox();
    }
}

internal sealed class CoursePriceReadModel
{
    public Guid CourseId { get; set; }

    public decimal Price { get; set; }
}

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).HasConversion(id => id.Value, value => new InvoiceId(value)).ValueGeneratedNever();
        builder.Property(i => i.EnrollmentId).HasConversion(id => id.Value, value => new EnrollmentId(value));
        builder.Property(i => i.CourseId).HasConversion(id => id.Value, value => new CourseId(value));
        builder.Property(i => i.StudentId).HasConversion(id => id.Value, value => new StudentId(value));
        builder.Property(i => i.Amount).HasConversion(m => m.Amount, value => Money.FromStorage(value)).HasPrecision(18, 2);
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.RowVersion).IsRowVersion();

        builder.HasIndex(i => i.EnrollmentId).IsUnique(); // one invoice per enrollment (BIL-01), also makes issuing idempotent
        builder.HasIndex(i => i.StudentId);
        builder.HasIndex(i => new { i.Status, i.DueAt });

        builder.HasMany(i => i.Attempts).WithOne().HasForeignKey(a => a.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(i => i.Attempts).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(i => i.RefundableUntil);
        builder.Ignore(i => i.DomainEvents);
    }
}

internal sealed class PaymentAttemptConfiguration : IEntityTypeConfiguration<PaymentAttempt>
{
    public void Configure(EntityTypeBuilder<PaymentAttempt> builder)
    {
        builder.ToTable("PaymentAttempts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasConversion(id => id.Value, value => new PaymentAttemptId(value)).ValueGeneratedNever();
        builder.Property(a => a.InvoiceId).HasConversion(id => id.Value, value => new InvoiceId(value));
        builder.Property(a => a.Amount).HasConversion(m => m.Amount, value => Money.FromStorage(value)).HasPrecision(18, 2);
        builder.Property(a => a.GatewayReference).HasMaxLength(100);
        builder.Property(a => a.FailureReason).HasMaxLength(500);
    }
}

internal sealed class CoursePriceReadModelConfiguration : IEntityTypeConfiguration<CoursePriceReadModel>
{
    public void Configure(EntityTypeBuilder<CoursePriceReadModel> builder)
    {
        builder.ToTable("CoursePrices");
        builder.HasKey(p => p.CourseId);
        builder.Property(p => p.CourseId).ValueGeneratedNever();
        builder.Property(p => p.Price).HasPrecision(18, 2);
    }
}

internal sealed class InvoiceRepository(BillingDbContext db) : IInvoiceRepository
{
    private IQueryable<Invoice> Aggregates => db.Invoices.Include(i => i.Attempts);

    public Task<Invoice?> GetByIdAsync(InvoiceId id, CancellationToken cancellationToken) =>
        Aggregates.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public Task<Invoice?> GetByEnrollmentIdAsync(EnrollmentId enrollmentId, CancellationToken cancellationToken) =>
        Aggregates.FirstOrDefaultAsync(i => i.EnrollmentId == enrollmentId, cancellationToken);

    public async Task<IReadOnlyList<InvoiceId>> GetOverdueIdsAsync(DateTimeOffset now, int take, CancellationToken cancellationToken) =>
        await db.Invoices
            .Where(i => i.Status == InvoiceStatus.Unpaid && i.DueAt <= now)
            .OrderBy(i => i.DueAt)
            .Select(i => i.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

    public void Add(Invoice invoice) => db.Invoices.Add(invoice);
}

internal sealed class BillingUnitOfWork(BillingDbContext db) : UnitOfWork<BillingDbContext>(db), IBillingUnitOfWork;

internal sealed class CoursePriceList(BillingDbContext db) : ICoursePriceList
{
    public async Task SaveAsync(Guid courseId, decimal price, CancellationToken cancellationToken)
    {
        var row = await db.CoursePrices.FindAsync([courseId], cancellationToken);
        if (row is null)
        {
            db.CoursePrices.Add(new CoursePriceReadModel { CourseId = courseId, Price = price });
        }
        else
        {
            row.Price = price;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Saved concurrently by a duplicate delivery.
        }
    }

    public async Task<decimal?> FindAsync(Guid courseId, CancellationToken cancellationToken) =>
        (await db.CoursePrices.AsNoTracking().FirstOrDefaultAsync(p => p.CourseId == courseId, cancellationToken))?.Price;
}
