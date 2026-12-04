using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CourseHub.BuildingBlocks.Application.Auth;
using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Presentation.Auth;
using CourseHub.BuildingBlocks.Presentation.Endpoints;
using CourseHub.BuildingBlocks.Presentation.Results;
using CourseHub.Modules.Users.Application.Abstractions;
using CourseHub.Modules.Users.Application.Users.Authentication;
using CourseHub.Modules.Users.Application.Users.Profiles;
using CourseHub.Modules.Users.Application.Users.Register;
using CourseHub.Modules.Users.Domain.Users;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CourseHub.Modules.Users.Presentation;

/// <summary>The Users module's HTTP entry points. Registered and mapped by the API host.</summary>
public static class UsersEndpoints
{
    public static IServiceCollection AddUsersPresentation(this IServiceCollection services) => services.AddValidation();

    public static IEndpointRouteBuilder MapUsersModule(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/users").WithTags("Users").MapEndpointsFrom(typeof(UsersEndpoints).Assembly);
        return app;
    }
}

// Presentation only translates HTTP <-> commands/queries. No rules here.

internal sealed record RegisterRequest(
    [Required, EmailAddress, MaxLength(Email.MaxLength)] string Email,
    [Required, MinLength(8)] string Password,
    [Required, MaxLength(FullName.MaxLength)] string FullName,
    [Required, MaxLength(PhoneNumber.MaxLength)] string PhoneNumber);

internal sealed class RegisterEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/register", async Task<Results<Created<RegisterResponse>, ProblemHttpResult>> (
                RegisterRequest request, ICommandHandler<RegisterCommand, RegisterResponse> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(
                    new RegisterCommand(request.Email, request.Password, request.FullName, request.PhoneNumber), cancellationToken);
                return result.IsSuccess ? TypedResults.Created("/users/me", result.Value) : result.ToProblem();
            })
            .AllowAnonymous()
            .ProducesErrors(UserErrors.InvalidEmail, UserErrors.InvalidFullName, UserErrors.InvalidPhoneNumber, AuthErrors.IdentityValidation, AuthErrors.EmailTaken)
            .WithName("Register")
            .WithSummary("Register a new student account");
}

internal sealed record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

internal sealed class LoginEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/login", async Task<Results<SignInHttpResult, ProblemHttpResult>> (
                LoginRequest request, ICommandHandler<LoginCommand, ClaimsPrincipal> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new LoginCommand(request.Email, request.Password), cancellationToken);

                // SignIn makes the Identity bearer-token handler write { accessToken, refreshToken, expiresIn }.
                return result.IsSuccess
                    ? TypedResults.SignIn(result.Value, authenticationScheme: IdentityConstants.BearerScheme)
                    : result.ToProblem();
            })
            .AllowAnonymous()
            .Produces<AccessTokenResponse>()
            .ProducesErrors(AuthErrors.InvalidCredentials, AuthErrors.LockedOut)
            .WithName("Login")
            .WithSummary("Sign in and receive an access token and a refresh token");
}

internal sealed record RefreshTokenRequest([Required] string RefreshToken);

internal sealed class RefreshTokenEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/refresh", async Task<Results<SignInHttpResult, ProblemHttpResult>> (
                RefreshTokenRequest request, ICommandHandler<RefreshTokenCommand, ClaimsPrincipal> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new RefreshTokenCommand(request.RefreshToken), cancellationToken);
                return result.IsSuccess
                    ? TypedResults.SignIn(result.Value, authenticationScheme: IdentityConstants.BearerScheme)
                    : result.ToProblem();
            })
            .AllowAnonymous()
            .Produces<AccessTokenResponse>()
            .ProducesErrors(AuthErrors.InvalidRefreshToken)
            .WithName("RefreshToken")
            .WithSummary("Get new tokens using a refresh token");
}

internal sealed class GetMyProfileEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/me", async Task<Results<Ok<UserProfileDto>, ProblemHttpResult>> (
                ClaimsPrincipal principal, IQueryHandler<GetMyProfileQuery, UserProfileDto> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new GetMyProfileQuery(principal.GetUserId()), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .RequireAuthorization()
            .ProducesErrors(UserErrors.NotFound)
            .WithName("GetMyProfile")
            .WithSummary("Get the signed-in user's profile");
}

internal sealed record UpdateMyProfileRequest(
    [Required, MaxLength(FullName.MaxLength)] string FullName,
    [Required, MaxLength(PhoneNumber.MaxLength)] string PhoneNumber);

internal sealed class UpdateMyProfileEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/me", async Task<Results<NoContent, ProblemHttpResult>> (
                UpdateMyProfileRequest request, ClaimsPrincipal principal, ICommandHandler<UpdateMyProfileCommand> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(
                    new UpdateMyProfileCommand(principal.GetUserId(), request.FullName, request.PhoneNumber), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .RequireAuthorization()
            .ProducesErrors(UserErrors.InvalidFullName, UserErrors.InvalidPhoneNumber, UserErrors.NotFound)
            .WithName("UpdateMyProfile")
            .WithSummary("Update the signed-in user's full name and phone number");
}

internal sealed class PromoteToInstructorEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{userId:guid}/promote", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid userId, ICommandHandler<PromoteToInstructorCommand> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new PromoteToInstructorCommand(userId), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .RequireAuthorization(Policies.InstructorOnly)
            .ProducesErrors(UserErrors.NotFound, AuthErrors.AlreadyInstructor, AuthErrors.IdentityValidation)
            .WithName("PromoteToInstructor")
            .WithSummary("Promote a user to instructor (instructors only)");
}
