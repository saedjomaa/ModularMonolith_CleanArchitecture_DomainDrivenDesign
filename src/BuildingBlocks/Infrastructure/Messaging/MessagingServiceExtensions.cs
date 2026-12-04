using System.Reflection;
using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CourseHub.BuildingBlocks.Infrastructure.Messaging;

/*
 How each module uses it:
 - A module that publishes events:  services.AddOutbox<XDbContext, XDomainEventMapper>();
                                     + options.AddOutboxInterceptor<XDbContext>(sp) when registering the DbContext
 - A module that consumes events:   services.AddInbox<XDbContext>(typeof(SomeApplicationType).Assembly);  // the module's Application assembly (where its handlers live)
 - The DbContext adds the tables:   modelBuilder.AddOutboxAndInbox();
 */
public static class MessagingServiceExtensions
{
    /// <summary>
    /// The module publishes integration events: registers its mapper, the <see cref="OutboxInterceptor{TContext}"/>
    /// (also call <see cref="AddOutboxInterceptor{TContext}"/> when registering the DbContext) and its outbox processor.
    /// </summary>
    public static IServiceCollection AddOutbox<TContext, TMapper>(this IServiceCollection services)
        where TContext : DbContext
        where TMapper : class, IDomainEventMapper<TContext>
    {
        services.AddMessagingOptions();
        services.AddSingleton<IDomainEventMapper<TContext>, TMapper>();
        services.AddSingleton<OutboxInterceptor<TContext>>();
        services.AddHostedService<OutboxProcessor<TContext>>();
        return services;
    }

    /// <summary>
    /// The module consumes integration events: registers its <see cref="IIntegrationEventHandler{TEvent}"/>s,
    /// subscribes its inbox to their event types, and starts its inbox processor.
    /// </summary>
    public static IServiceCollection AddInbox<TContext>(this IServiceCollection services, Assembly moduleAssembly)
        where TContext : DbContext
    {
        services.AddMessagingOptions();
        services.AddIntegrationEventHandlersFrom(moduleAssembly);

        var subscribedTypes = moduleAssembly.DefinedTypes
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .SelectMany(type => type.ImplementedInterfaces)
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>))
            .Select(i => IntegrationEventSerializer.TypeName(i.GetGenericArguments()[0]))
            .ToHashSet();

        services.AddSingleton<IInboxWriter>(sp => new InboxWriter<TContext>(
            sp.GetRequiredService<IServiceScopeFactory>(), sp.GetRequiredService<TimeProvider>(), subscribedTypes));

        services.AddHostedService(sp => ActivatorUtilities.CreateInstance<InboxProcessor<TContext>>(sp, moduleAssembly));
        return services;
    }

    /// <summary>Adds the module's <see cref="OutboxInterceptor{TContext}"/> to its DbContext options.</summary>
    public static DbContextOptionsBuilder AddOutboxInterceptor<TContext>(this DbContextOptionsBuilder options, IServiceProvider services)
        where TContext : DbContext =>
        options.AddInterceptors(services.GetRequiredService<OutboxInterceptor<TContext>>());

    private static void AddMessagingOptions(this IServiceCollection services) =>
        services.AddOptions<MessagingOptions>().BindConfiguration(MessagingOptions.SectionName);
}
