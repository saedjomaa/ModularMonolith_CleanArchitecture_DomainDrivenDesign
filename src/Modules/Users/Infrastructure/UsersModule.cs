using CourseHub.BuildingBlocks.Application.Auth;
using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.BuildingBlocks.Infrastructure;
using CourseHub.BuildingBlocks.Infrastructure.Messaging;
using CourseHub.Modules.Users.Application.Abstractions;
using CourseHub.Modules.Users.Application.Users.Register;
using CourseHub.Modules.Users.Domain.Users;
using CourseHub.Modules.Users.Infrastructure.Identity;
using CourseHub.Modules.Users.Infrastructure.Persistence;
using CourseHub.Modules.Users.Infrastructure.Seeding;
using CourseHub.Modules.Users.IntegrationEvents;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CourseHub.Modules.Users.Infrastructure;

/// <summary>The Users module's composition root: everything the module needs, registered in one place.</summary>
public static class UsersModule
{
    public static IServiceCollection AddUsersModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<UsersDbContext>(configuration, UsersDbContext.Schema, publishesEvents: true);
        services.AddOutbox<UsersDbContext, UsersDomainEventMapper>();

        // Identity bearer tokens (the tokens MapIdentityApi uses), without MapIdentityApi's endpoints.
        services.AddAuthentication(IdentityConstants.BearerScheme).AddBearerToken(IdentityConstants.BearerScheme);
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.StudentOnly, policy => policy.RequireRole(Roles.Student))
            .AddPolicy(Policies.InstructorOnly, policy => policy.RequireRole(Roles.Instructor));

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true; // USR-02
                options.Password.RequiredLength = 8;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<UsersDbContext>()
            .AddSignInManager();

        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IUserProfileRepository, UserProfileRepository>();
        services.AddScoped<IUsersUnitOfWork, UsersUnitOfWork>();

        services.Configure<SeedInstructorOptions>(configuration.GetSection(SeedInstructorOptions.SectionName));
        services.AddHostedService<UsersDevelopmentSeeder>(); // after the migrator registered by AddModuleDbContext

        services.AddHandlersFrom(typeof(RegisterCommand).Assembly, typeof(UsersModule).Assembly);
        return services;
    }
}

/// <summary>Which domain events leave the module, and as what (the published language).</summary>
internal sealed class UsersDomainEventMapper : IDomainEventMapper<UsersDbContext>
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent, Guid eventId, DateTimeOffset occurredAt) => domainEvent switch
    {
        UserRegisteredDomainEvent e => new UserRegistered(eventId, occurredAt, e.UserId.Value, e.Email.Value, e.FullName.Value),
        UserProfileUpdatedDomainEvent e => new UserProfileUpdated(eventId, occurredAt, e.UserId.Value, e.Email.Value, e.FullName.Value),
        _ => null
    };
}
