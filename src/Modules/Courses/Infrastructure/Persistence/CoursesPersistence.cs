using CourseHub.BuildingBlocks.Infrastructure.Messaging;
using CourseHub.BuildingBlocks.Infrastructure.Persistence;
using CourseHub.Modules.Courses.Application.Courses;
using CourseHub.Modules.Courses.Domain.Courses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CourseHub.Modules.Courses.Infrastructure.Persistence;

internal sealed class CoursesDbContext(DbContextOptions<CoursesDbContext> options) : DbContext(options)
{
    public const string Schema = "courses";

    public DbSet<Course> Courses => Set<Course>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CoursesDbContext).Assembly);
        modelBuilder.AddOutbox(); // publishes events, consumes none
    }
}

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasConversion(id => id.Value, value => new CourseId(value)).ValueGeneratedNever();

        builder.Property(c => c.InstructorId).HasConversion(id => id.Value, value => new InstructorId(value));
        builder.HasIndex(c => c.InstructorId);

        builder.Property(c => c.Title)
            .HasConversion(t => t.Value, value => CourseTitle.FromStorage(value))
            .HasMaxLength(CourseTitle.MaxLength)
            .IsRequired();

        builder.Property(c => c.Description)
            .HasConversion(d => d!.Value, value => CourseDescription.FromStorage(value))
            .HasMaxLength(CourseDescription.MaxLength);

        builder.Property(c => c.Price)
            .HasConversion(p => p!.Amount, value => CoursePrice.FromStorage(value))
            .HasPrecision(18, 2);

        builder.Property(c => c.Capacity)
            .HasConversion(c => c.Value, value => Capacity.FromStorage(value))
            .IsRequired();

        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(c => new { c.Status, c.PublishedAt });

        builder.Property(c => c.RowVersion).IsRowVersion();
        builder.Ignore(c => c.DomainEvents);
    }
}

internal sealed class CourseRepository(CoursesDbContext db) : ICourseRepository
{
    public Task<Course?> GetByIdAsync(CourseId id, CancellationToken cancellationToken) =>
        db.Courses.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public void Add(Course course) => db.Courses.Add(course);
}

internal sealed class CoursesUnitOfWork(CoursesDbContext db) : UnitOfWork<CoursesDbContext>(db), ICoursesUnitOfWork;
