using CourseHub.BuildingBlocks.Infrastructure.Messaging;
using CourseHub.BuildingBlocks.Infrastructure.Persistence;
using CourseHub.Modules.Enrollment.Application.IntegrationEventHandlers;
using CourseHub.Modules.Enrollment.Application.Seats;
using CourseHub.Modules.Enrollment.Domain.Seats;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CourseHub.Modules.Enrollment.Infrastructure.Persistence;

internal sealed class EnrollmentDbContext(DbContextOptions<EnrollmentDbContext> options) : DbContext(options)
{
    public const string Schema = "enrollment";

    public DbSet<CourseSeats> CourseSeats => Set<CourseSeats>();

    public DbSet<StudentEnrollment> Enrollments => Set<StudentEnrollment>();

    public DbSet<WaitlistEntry> WaitlistEntries => Set<WaitlistEntry>();

    /// <summary>Local read model fed by the Users context's events. Not part of any aggregate.</summary>
    public DbSet<StudentReadModel> Students => Set<StudentReadModel>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EnrollmentDbContext).Assembly);
        modelBuilder.AddOutboxAndInbox();
    }
}

/// <summary>A local copy of a student's name and email, written only by the Users event handlers.</summary>
internal sealed class StudentReadModel
{
    public Guid Id { get; set; }

    public required string FullName { get; set; }

    public required string Email { get; set; }
}

internal sealed class CourseSeatsConfiguration : IEntityTypeConfiguration<CourseSeats>
{
    public void Configure(EntityTypeBuilder<CourseSeats> builder)
    {
        builder.ToTable("CourseSeats");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasConversion(id => id.Value, value => new CourseId(value)).ValueGeneratedNever();
        builder.Property(s => s.InstructorId).HasConversion(id => id.Value, value => new InstructorId(value));
        builder.Property(s => s.Capacity).HasConversion(c => c.Value, value => SeatCapacity.FromStorage(value));
        builder.Property(s => s.RowVersion).IsRowVersion();

        // The aggregate's inner entities: loaded and saved with the root, through its private lists.
        builder.HasMany(s => s.Enrollments).WithOne().HasForeignKey(e => e.CourseId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Enrollments).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(s => s.Waitlist).WithOne().HasForeignKey(w => w.CourseId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Waitlist).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(s => s.DomainEvents);
    }
}

internal sealed class StudentEnrollmentConfiguration : IEntityTypeConfiguration<StudentEnrollment>
{
    public void Configure(EntityTypeBuilder<StudentEnrollment> builder)
    {
        builder.ToTable("Enrollments");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasConversion(id => id.Value, value => new EnrollmentId(value)).ValueGeneratedNever();
        builder.Property(e => e.CourseId).HasConversion(id => id.Value, value => new CourseId(value));
        builder.Property(e => e.StudentId).HasConversion(id => id.Value, value => new StudentId(value));
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.CancellationReason).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(e => new { e.StudentId, e.CourseId });
    }
}

internal sealed class WaitlistEntryConfiguration : IEntityTypeConfiguration<WaitlistEntry>
{
    public void Configure(EntityTypeBuilder<WaitlistEntry> builder)
    {
        builder.ToTable("WaitlistEntries");
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).HasConversion(id => id.Value, value => new WaitlistEntryId(value)).ValueGeneratedNever();
        builder.Property(w => w.CourseId).HasConversion(id => id.Value, value => new CourseId(value));
        builder.Property(w => w.StudentId).HasConversion(id => id.Value, value => new StudentId(value));
        builder.HasIndex(w => new { w.CourseId, w.StudentId }).IsUnique(); // ENR-05 also enforced by the database
    }
}

internal sealed class StudentReadModelConfiguration : IEntityTypeConfiguration<StudentReadModel>
{
    public void Configure(EntityTypeBuilder<StudentReadModel> builder)
    {
        builder.ToTable("Students");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.FullName).HasMaxLength(200);
        builder.Property(s => s.Email).HasMaxLength(256);
    }
}

internal sealed class CourseSeatsRepository(EnrollmentDbContext db) : ICourseSeatsRepository
{
    // An aggregate is always loaded whole: the root with all its inner entities.
    private IQueryable<CourseSeats> Aggregates => db.CourseSeats.Include(s => s.Enrollments).Include(s => s.Waitlist);

    public Task<CourseSeats?> GetByCourseIdAsync(CourseId courseId, CancellationToken cancellationToken) =>
        Aggregates.FirstOrDefaultAsync(s => s.Id == courseId, cancellationToken);

    public async Task<CourseSeats?> GetByEnrollmentIdAsync(EnrollmentId enrollmentId, CancellationToken cancellationToken)
    {
        var courseIds = await db.Enrollments
            .Where(e => e.Id == enrollmentId)
            .Select(e => e.CourseId)
            .Take(1)
            .ToListAsync(cancellationToken);

        return courseIds.Count == 0 ? null : await GetByCourseIdAsync(courseIds[0], cancellationToken);
    }

    public void Add(CourseSeats seats) => db.CourseSeats.Add(seats);
}

internal sealed class EnrollmentUnitOfWork(EnrollmentDbContext db) : UnitOfWork<EnrollmentDbContext>(db), IEnrollmentUnitOfWork;

internal sealed class StudentDirectory(EnrollmentDbContext db) : IStudentDirectory
{
    public async Task SaveAsync(Guid studentId, string fullName, string email, CancellationToken cancellationToken)
    {
        var student = await db.Students.FindAsync([studentId], cancellationToken);
        if (student is null)
        {
            db.Students.Add(new StudentReadModel { Id = studentId, FullName = fullName, Email = email });
        }
        else
        {
            student.FullName = fullName;
            student.Email = email;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Saved concurrently by a duplicate delivery: same data, nothing to do.
        }
    }
}
