using CourseHub.BuildingBlocks.Domain;
using Microsoft.AspNetCore.Routing;

namespace CourseHub.BuildingBlocks.Presentation.Endpoints;
/*
 A small interface with a single method, Map. Every endpoint is a class that implements it and defines the route, the HTTP method and the authorization inside it.
 */
/// <summary>
/// A Minimal API endpoint of a module's Presentation layer.
/// <paramref name="app"/> is the module's route group (e.g. <c>/courses</c>).
/// </summary>
public interface IEndpoint
{
    void Map(IEndpointRouteBuilder app);
}
