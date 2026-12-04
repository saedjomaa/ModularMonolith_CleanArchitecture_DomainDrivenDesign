using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CourseHub.BuildingBlocks.Application.Auth;
using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Presentation.Auth;
using CourseHub.BuildingBlocks.Presentation.Endpoints;
using CourseHub.BuildingBlocks.Presentation.Results;
using CourseHub.Modules.Courses.Application.Courses;
using CourseHub.Modules.Courses.Domain.Courses;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CourseHub.Modules.Courses.Presentation;

public static class CoursesEndpoints
{
    public static IServiceCollection AddCoursesPresentation(this IServiceCollection services) => services.AddValidation();

    public static IEndpointRouteBuilder MapCoursesModule(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/courses").WithTags("Courses").MapEndpointsFrom(typeof(CoursesEndpoints).Assembly);
        return app;
    }
}

internal sealed record CourseRequest(
    [Required, MaxLength(CourseTitle.MaxLength)] string Title,
    [MaxLength(CourseDescription.MaxLength)] string? Description,
    [Range(CoursePrice.Min, CoursePrice.Max)] decimal? Price,
    [Range(1, Capacity.Max)] int Capacity);

internal sealed class CreateCourseEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(string.Empty, async Task<Results<Created<CreateCourseResponse>, ProblemHttpResult>> (
                CourseRequest request, ClaimsPrincipal principal,
                ICommandHandler<CreateCourseCommand, CreateCourseResponse> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(
                    new CreateCourseCommand(principal.GetUserId(), request.Title, request.Description, request.Price, request.Capacity),
                    cancellationToken);
                return result.IsSuccess ? TypedResults.Created($"/courses/{result.Value.Id}", result.Value) : result.ToProblem();
            })
            .RequireAuthorization(Policies.InstructorOnly)
            .ProducesErrors(CourseErrors.InvalidTitle, CourseErrors.InvalidDescription, CourseErrors.InvalidPrice, CourseErrors.InvalidCapacity)
            .WithName("CreateCourse")
            .WithSummary("Create a draft course (instructors only)");
}

internal sealed class UpdateCourseEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/{courseId:guid}", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid courseId, CourseRequest request, ClaimsPrincipal principal,
                ICommandHandler<UpdateCourseCommand> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(
                    new UpdateCourseCommand(courseId, principal.GetUserId(), request.Title, request.Description, request.Price, request.Capacity),
                    cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .RequireAuthorization(Policies.InstructorOnly)
            .ProducesErrors(
                CourseErrors.NotFound, CourseErrors.NotOwner, CourseErrors.PriceRequired, CourseErrors.InvalidTitle,
                CourseErrors.InvalidDescription, CourseErrors.InvalidPrice, CourseErrors.InvalidCapacity)
            .WithName("UpdateCourse")
            .WithSummary("Change a course's title, description, price and capacity (owner only)");
}

internal sealed class PublishCourseEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{courseId:guid}/publish", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid courseId, ClaimsPrincipal principal, ICommandHandler<PublishCourseCommand> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new PublishCourseCommand(courseId, principal.GetUserId()), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .RequireAuthorization(Policies.InstructorOnly)
            .ProducesErrors(CourseErrors.NotFound, CourseErrors.NotOwner, CourseErrors.AlreadyPublished, CourseErrors.PriceRequired, CourseErrors.InstructorRequired)
            .WithName("PublishCourse")
            .WithSummary("Publish a course (owner only; needs a price)");
}

internal sealed class GetCourseEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/{courseId:guid}", async Task<Results<Ok<CourseDetailsDto>, ProblemHttpResult>> (
                Guid courseId, ClaimsPrincipal principal, IQueryHandler<GetCourseQuery, CourseDetailsDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new GetCourseQuery(courseId, principal.TryGetUserId()), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .AllowAnonymous()
            .ProducesErrors(CourseErrors.NotFound)
            .WithName("GetCourse")
            .WithSummary("Get a course (drafts are visible to their owner only)");
}

internal sealed class GetPublishedCoursesEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(string.Empty, async Task<Ok<PagedCoursesDto>> (
                IQueryHandler<GetPublishedCoursesQuery, PagedCoursesDto> handler, CancellationToken cancellationToken,
                int page = 1, int pageSize = GetPublishedCoursesQuery.DefaultPageSize) =>
                TypedResults.Ok((await handler.HandleAsync(new GetPublishedCoursesQuery(page, pageSize), cancellationToken)).Value))
            .AllowAnonymous()
            .WithName("GetPublishedCourses")
            .WithSummary("The public catalog: published courses, newest first");
}

internal sealed class GetMyCoursesEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/mine", async Task<Ok<IReadOnlyList<CourseSummaryDto>>> (
                ClaimsPrincipal principal, IQueryHandler<GetMyCoursesQuery, IReadOnlyList<CourseSummaryDto>> handler,
                CancellationToken cancellationToken) =>
                TypedResults.Ok((await handler.HandleAsync(new GetMyCoursesQuery(principal.GetUserId()), cancellationToken)).Value))
            .RequireAuthorization(Policies.InstructorOnly)
            .WithName("GetMyCourses")
            .WithSummary("List my courses, drafts included (instructors only)");
}
