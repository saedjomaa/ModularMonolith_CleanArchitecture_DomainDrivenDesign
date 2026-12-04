using CourseHub.BuildingBlocks.Application.Auth;
using CourseHub.Modules.Users.Domain.Users;
using CourseHub.Modules.Users.Infrastructure.Identity;
using CourseHub.Modules.Users.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CourseHub.Modules.Users.Infrastructure.Seeding;

/// <summary>The development instructor account (USR-04), from "Users:SeedInstructor". Local test values only.</summary>
internal sealed class SeedInstructorOptions
{
    public const string SectionName = "Users:SeedInstructor";

    public string? Email { get; init; }

    public string? Password { get; init; }

    public string FullName { get; init; } = "Default Instructor";

    public string PhoneNumber { get; init; } = "0590000000";
}

/// <summary>
/// Development only: creates the default instructor (USR-04) with a profile, if missing.
/// Goes through the domain (<see cref="UserProfile.Register"/>), so UserRegistered is published like for any user.
/// </summary>
internal sealed partial class UsersDevelopmentSeeder(
    IServiceScopeFactory scopeFactory,
    IHostEnvironment environment,
    IOptions<SeedInstructorOptions> seedOptions,
    TimeProvider clock,
    ILogger<UsersDevelopmentSeeder> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var seed = seedOptions.Value;
        if (!environment.IsDevelopment() || string.IsNullOrWhiteSpace(seed.Email) || string.IsNullOrWhiteSpace(seed.Password))
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        if (await userManager.FindByEmailAsync(seed.Email) is not null)
        {
            return;
        }

        var email = Email.Create(seed.Email);
        var fullName = FullName.Create(seed.FullName);
        var phoneNumber = PhoneNumber.Create(seed.PhoneNumber);
        if (email.IsFailure || fullName.IsFailure || phoneNumber.IsFailure)
        {
            throw new InvalidOperationException("Invalid Users:SeedInstructor settings.");
        }

        var db = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var id = UserId.New();
        var user = new ApplicationUser { Id = id.Value, UserName = email.Value.Value, Email = email.Value.Value };
        var result = await userManager.CreateAsync(user, seed.Password);
        if (result.Succeeded)
        {
            result = await userManager.AddToRoleAsync(user, Roles.Instructor);
        }

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not seed the instructor: {string.Join(" ", result.Errors.Select(e => e.Description))}");
        }

        db.UserProfiles.Add(UserProfile.Register(id, email.Value, fullName.Value, phoneNumber.Value, clock.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        LogSeeded(seed.Email);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded development instructor {Email}")]
    private partial void LogSeeded(string email);
}
