using System.Security.Claims;
using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Presentation.Auth;
using CourseHub.BuildingBlocks.Presentation.Endpoints;
using CourseHub.Modules.Notifications.Application.Messages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CourseHub.Modules.Notifications.Presentation;

public static class NotificationsEndpoints
{
    public static IServiceCollection AddNotificationsPresentation(this IServiceCollection services) => services.AddValidation();

    public static IEndpointRouteBuilder MapNotificationsModule(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/notifications").WithTags("Notifications").MapEndpointsFrom(typeof(NotificationsEndpoints).Assembly);
        return app;
    }
}

internal sealed class GetMyMessagesEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/mine", async Task<Ok<IReadOnlyList<MessageDto>>> (
                ClaimsPrincipal principal, IQueryHandler<GetMyMessagesQuery, IReadOnlyList<MessageDto>> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok((await handler.HandleAsync(new GetMyMessagesQuery(principal.GetUserId()), cancellationToken)).Value))
            .RequireAuthorization()
            .WithName("GetMyMessages")
            .WithSummary("Messages sent to me, newest first (the message log, NTF-02)");
}
