using System.Security.Claims;
using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Users.Application.Abstractions;

namespace CourseHub.Modules.Users.Application.Users.Authentication;

/*
 Login and refresh return a ClaimsPrincipal (a BCL type, not ASP.NET Core). The Presentation layer turns it
 into the bearer tokens with TypedResults.SignIn(...). Application knows nothing about HTTP or token formats.
*/

internal sealed record LoginCommand(string Email, string Password) : ICommand<ClaimsPrincipal>;

internal sealed class LoginCommandHandler(IIdentityService identity) : ICommandHandler<LoginCommand, ClaimsPrincipal>
{
    public Task<Result<ClaimsPrincipal>> HandleAsync(LoginCommand command, CancellationToken cancellationToken) =>
        identity.CheckCredentialsAsync(command.Email, command.Password);
}

internal sealed record RefreshTokenCommand(string RefreshToken) : ICommand<ClaimsPrincipal>;

internal sealed class RefreshTokenCommandHandler(IIdentityService identity) : ICommandHandler<RefreshTokenCommand, ClaimsPrincipal>
{
    public Task<Result<ClaimsPrincipal>> HandleAsync(RefreshTokenCommand command, CancellationToken cancellationToken) =>
        identity.RefreshAsync(command.RefreshToken);
}
