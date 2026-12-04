using System.Reflection;
using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Infrastructure.Messaging;
using CourseHub.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CourseHub.BuildingBlocks.Infrastructure;

/// <summary>Helpers every module's composition root (<c>&lt;X&gt;Module</c>) uses.</summary>
public static class ModuleRegistration
{
    public const string ConnectionStringName = "CourseHub";

    /// <summary>Registers what all modules share. Called once by the API host.</summary>
    public static IServiceCollection AddBuildingBlocks(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }

    /// <summary>
    /// Registers a module's DbContext on the shared database, with its own schema for the migrations history,
    /// the outbox interceptor when the module publishes events, and the development migrator.
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services, IConfiguration configuration, string schema, bool publishesEvents)
        where TContext : DbContext
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddDbContext<TContext>((sp, options) =>
        {
            options.UseSqlServer(
                connectionString,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema));

            if (publishesEvents)
            {
                options.AddOutboxInterceptor<TContext>(sp);
            }
        });

        services.AddHostedService<DevelopmentMigrator<TContext>>();
        return services;
    }

    /// <summary>
    /// Registers every command and query handler found in <paramref name="assemblies"/> (internal types included)
    /// under its handler interface, so endpoints receive e.g. <c>ICommandHandler&lt;PublishCourseCommand&gt;</c>.
    /// </summary>
    public static IServiceCollection AddHandlersFrom(this IServiceCollection services, params Assembly[] assemblies)
    {
        Type[] handlerInterfaces = [typeof(ICommandHandler<>), typeof(ICommandHandler<,>), typeof(IQueryHandler<,>)];

        var registrations = assemblies
            .SelectMany(assembly => assembly.DefinedTypes)
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .SelectMany(type => type.ImplementedInterfaces
                .Where(i => i.IsGenericType && handlerInterfaces.Contains(i.GetGenericTypeDefinition()))
                .Select(i => ServiceDescriptor.Scoped(i, type)));

        foreach (var registration in registrations)
        {
            services.TryAdd(registration);
        }

        return services;
    }

    /// <summary>Registers every <see cref="IIntegrationEventHandler{TEvent}"/> in <paramref name="assembly"/> as scoped.</summary>
    public static IServiceCollection AddIntegrationEventHandlersFrom(this IServiceCollection services, Assembly assembly)
    {
        var registrations = assembly.DefinedTypes
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .SelectMany(type => type.ImplementedInterfaces
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>))
                .Select(i => ServiceDescriptor.Scoped(i, type)));

        services.TryAddEnumerable(registrations);
        return services;
    }
}
