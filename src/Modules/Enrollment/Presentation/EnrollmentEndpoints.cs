using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CourseHub.BuildingBlocks.Application.Auth;
using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Application.Persistence;
using CourseHub.BuildingBlocks.Presentation.Auth;
using CourseHub.BuildingBlocks.Presentation.Endpoints;
using CourseHub.BuildingBlocks.Presentation.Results;
using CourseHub.Modules.Enrollment.Application.Seats;
using CourseHub.Modules.Enrollment.Domain.Seats;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CourseHub.Modules.Enrollment.Presentation;

public static class EnrollmentEndpoints
{
    public static IServiceCollection AddEnrollmentPresentation(this IServiceCollection services) => services.AddValidation();

    public static IEndpointRouteBuilder MapEnrollmentModule(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/enrollments").WithTags("Enrollment").MapEndpointsFrom(typeof(EnrollmentEndpoints).Assembly);
        return app;
    }
}

internal sealed record EnrollRequest([Required] Guid CourseId);

internal sealed class EnrollInCourseEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(string.Empty, async Task<Results<Ok<EnrollResponse>, ProblemHttpResult>> (
                EnrollRequest request, ClaimsPrincipal principal,
                ICommandHandler<EnrollInCourseCommand, EnrollResponse> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new EnrollInCourseCommand(request.CourseId, principal.GetUserId()), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .RequireAuthorization(Policies.StudentOnly)
            .ProducesErrors(
                EnrollmentErrors.CourseNotAvailable, EnrollmentErrors.AlreadyEnrolled, EnrollmentErrors.AlreadyWaitlisted,
                ApplicationErrors.ConcurrencyConflict)
            .WithName("EnrollInCourse")
            .WithSummary("Enroll in a published course: take a seat (Pending) or join the waitlist");
}

internal sealed class CancelEnrollmentEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{enrollmentId:guid}/cancel", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid enrollmentId, ClaimsPrincipal principal, ICommandHandler<CancelEnrollmentCommand> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new CancelEnrollmentCommand(enrollmentId, principal.GetUserId()), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .RequireAuthorization(Policies.StudentOnly)
            .ProducesErrors(EnrollmentErrors.EnrollmentNotFound, EnrollmentErrors.AlreadyCancelled, ApplicationErrors.ConcurrencyConflict)
            .WithName("CancelEnrollment")
            .WithSummary("Cancel my enrollment; the first waiting student takes the seat");
}

internal sealed class LeaveWaitlistEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/waitlist/{courseId:guid}", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid courseId, ClaimsPrincipal principal, ICommandHandler<LeaveWaitlistCommand> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new LeaveWaitlistCommand(courseId, principal.GetUserId()), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .RequireAuthorization(Policies.StudentOnly)
            .ProducesErrors(EnrollmentErrors.NotOnWaitlist, ApplicationErrors.ConcurrencyConflict)
            .WithName("LeaveWaitlist")
            .WithSummary("Leave a course's waitlist");
}

internal sealed class GetMyEnrollmentsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/mine", async Task<Ok<MyEnrollmentsDto>> (
                ClaimsPrincipal principal, IQueryHandler<GetMyEnrollmentsQuery, MyEnrollmentsDto> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok((await handler.HandleAsync(new GetMyEnrollmentsQuery(principal.GetUserId()), cancellationToken)).Value))
            .RequireAuthorization(Policies.StudentOnly)
            .WithName("GetMyEnrollments")
            .WithSummary("My enrollments and waitlist positions");
}

internal sealed class GetCourseStudentsEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/courses/{courseId:guid}/students", async Task<Results<Ok<CourseStudentsDto>, ProblemHttpResult>> (
                Guid courseId, ClaimsPrincipal principal, IQueryHandler<GetCourseStudentsQuery, CourseStudentsDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new GetCourseStudentsQuery(courseId, principal.GetUserId()), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .RequireAuthorization(Policies.InstructorOnly)
            .ProducesErrors(EnrollmentErrors.CourseNotAvailable, EnrollmentErrors.NotCourseOwner)
            .WithName("GetCourseStudents")
            .WithSummary("Students enrolled in my course, and its waitlist (owner only)");
}
