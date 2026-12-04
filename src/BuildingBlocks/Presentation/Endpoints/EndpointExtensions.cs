using CourseHub.BuildingBlocks.Domain;
using System.Reflection;
using Microsoft.AspNetCore.Routing;

namespace CourseHub.BuildingBlocks.Presentation.Endpoints;

public static class EndpointExtensions
{
    /*
     Contains one method, MapEndpointsFrom(assembly), which works in three steps:
    It searches the module's assembly for every class that implements IEndpoint and is neither abstract nor an interface. The search includes internal classes, which matters because everything in a module is internal.
    It creates an instance of each class with Activator.CreateInstance(type, nonPublic: true).
    It calls Map(app) on each instance, so the endpoint is registered inside the module's route group.
     */
    /// <summary>
    /// Finds every <see cref="IEndpoint"/> in <paramref name="assembly"/> (internal types included)
    /// and maps it onto <paramref name="app"/>.
    /// </summary>
    public static IEndpointRouteBuilder MapEndpointsFrom(this IEndpointRouteBuilder app, Assembly assembly)
    {
        var endpointTypes = assembly.DefinedTypes
            .Where(type => type is { IsAbstract: false, IsInterface: false } && type.IsAssignableTo(typeof(IEndpoint)));

        foreach (var type in endpointTypes)
        {
            var endpoint = (IEndpoint)Activator.CreateInstance(type, nonPublic: true)!;
            endpoint.Map(app);
        }

        return app;
    }
}
