using CourseHub.BuildingBlocks.Application.Auth;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.BuildingBlocks.Infrastructure.Messaging;
using CourseHub.BuildingBlocks.Infrastructure.Persistence;
using CourseHub.Modules.Users.Application.Abstractions;
using CourseHub.Modules.Users.Domain.Users;
using CourseHub.Modules.Users.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CourseHub.Modules.Users.Infrastructure.Persistence;

/// <summary>The Users module's own DbContext: Identity tables + profiles + outbox, in schema "users".</summary>
internal sealed class UsersDbContext(DbContextOptions<UsersDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public const string Schema = "users";

    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(Schema);
        builder.ApplyConfigurationsFromAssembly(typeof(UsersDbContext).Assembly);
        builder.AddOutbox();
    }
}

/// <summary>Maps the aggregate and its value objects to columns. The domain classes know nothing about this.</summary>
internal sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("UserProfiles");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasConversion(id => id.Value, value => new UserId(value)).ValueGeneratedNever();

        builder.Property(p => p.Email)
            .HasConversion(email => email.Value, value => Email.FromStorage(value))
            .HasMaxLength(Email.MaxLength)
            .IsRequired();

        builder.Property(p => p.FullName)
            .HasConversion(name => name.Value, value => FullName.FromStorage(value))
            .HasMaxLength(FullName.MaxLength)
            .IsRequired();

        builder.Property(p => p.PhoneNumber)
            .HasConversion(phone => phone.Value, value => PhoneNumber.FromStorage(value))
            .HasMaxLength(PhoneNumber.MaxLength)
            .IsRequired();

        builder.Ignore(p => p.DomainEvents);
    }
}

/// <summary>Seeds the two roles (USR-03) through the migration, with fixed ids so the migration stays stable.</summary>
internal sealed class RoleConfiguration : IEntityTypeConfiguration<IdentityRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRole<Guid>> builder) =>
        builder.HasData(
            new IdentityRole<Guid>
            {
                Id = new Guid("0197a1c0-0000-7000-8000-000000000001"),
                Name = Roles.Student,
                NormalizedName = Roles.Student.ToUpperInvariant(),
                ConcurrencyStamp = "student-role"
            },
            new IdentityRole<Guid>
            {
                Id = new Guid("0197a1c0-0000-7000-8000-000000000002"),
                Name = Roles.Instructor,
                NormalizedName = Roles.Instructor.ToUpperInvariant(),
                ConcurrencyStamp = "instructor-role"
            });
}

internal sealed class UserProfileRepository(UsersDbContext db) : IUserProfileRepository
{
    public Task<UserProfile?> GetByIdAsync(UserId id, CancellationToken cancellationToken) =>
        db.UserProfiles.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public void Add(UserProfile profile) => db.UserProfiles.Add(profile);
}

internal sealed class UsersUnitOfWork(UsersDbContext db) : UnitOfWork<UsersDbContext>(db), IUsersUnitOfWork
{
    public async Task<Result<T>> ExecuteInTransactionAsync<T>(Func<Task<Result<T>>> work, CancellationToken cancellationToken)
    {
        await using var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);

        var result = await work();
        if (result.IsSuccess)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return result; // disposing an uncommitted transaction rolls it back
    }
}
