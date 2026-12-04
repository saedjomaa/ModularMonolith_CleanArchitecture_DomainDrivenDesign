using System.Security.Claims;
using CourseHub.BuildingBlocks.Application.Auth;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Users.Application.Abstractions;
using CourseHub.Modules.Users.Domain.Users;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace CourseHub.Modules.Users.Infrastructure.Identity;

/// <summary>The login account. Identity owns the password, roles and security stamp; the profile is in the domain.</summary>
internal sealed class ApplicationUser : IdentityUser<Guid>;

/// <summary>ADAPTER: implements the Application's <see cref="IIdentityService"/> port with ASP.NET Core Identity.</summary>
internal sealed class IdentityService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IOptionsMonitor<BearerTokenOptions> bearerTokenOptions,
    TimeProvider clock) : IIdentityService
{
    public async Task<Result> CreateUserAsync(UserId id, Email email, string password, string role, CancellationToken cancellationToken)
    {
        var user = new ApplicationUser { Id = id.Value, UserName = email.Value, Email = email.Value };

        var created = await userManager.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            return FromIdentity(created); // USR-02 (duplicate email) or a weak password
        }

        var roleAdded = await userManager.AddToRoleAsync(user, role); // USR-03
        return roleAdded.Succeeded ? Result.Success() : FromIdentity(roleAdded);
    }

    public async Task<Result<ClaimsPrincipal>> CheckCredentialsAsync(string email, string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return AuthErrors.InvalidCredentials;
        }

        var check = await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (check.IsLockedOut)
        {
            return AuthErrors.LockedOut;
        }

        if (!check.Succeeded)
        {
            return AuthErrors.InvalidCredentials;
        }

        return await signInManager.CreateUserPrincipalAsync(user);
    }

    public async Task<Result<ClaimsPrincipal>> RefreshAsync(string refreshToken)
    {
        var protector = bearerTokenOptions.Get(IdentityConstants.BearerScheme).RefreshTokenProtector;
        var ticket = protector.Unprotect(refreshToken);

        if (ticket?.Properties.ExpiresUtc is not { } expiresAt || clock.GetUtcNow() >= expiresAt)
        {
            return AuthErrors.InvalidRefreshToken;
        }

        // Fails when the security stamp changed (e.g. password change), which revokes old refresh tokens.
        if (await signInManager.ValidateSecurityStampAsync(ticket.Principal) is not { } user)
        {
            return AuthErrors.InvalidRefreshToken;
        }

        return await signInManager.CreateUserPrincipalAsync(user);
    }

    public async Task<Result> PromoteToInstructorAsync(UserId id, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(id.Value.ToString());
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        if (await userManager.IsInRoleAsync(user, Roles.Instructor))
        {
            return AuthErrors.AlreadyInstructor;
        }

        // The Instructor role replaces Student. The new role is in the user's next token (login or refresh).
        var added = await userManager.AddToRoleAsync(user, Roles.Instructor);
        if (!added.Succeeded)
        {
            return FromIdentity(added);
        }

        if (await userManager.IsInRoleAsync(user, Roles.Student))
        {
            var removed = await userManager.RemoveFromRoleAsync(user, Roles.Student);
            if (!removed.Succeeded)
            {
                return FromIdentity(removed);
            }
        }

        return Result.Success();
    }

    /// <summary>
    /// Translates Identity's errors into ours: a duplicate email becomes <see cref="AuthErrors.EmailTaken"/> (409);
    /// other errors become field errors under <c>password</c> or <c>email</c> (400).
    /// </summary>
    private static Error FromIdentity(IdentityResult result)
    {
        var codes = result.Errors.Select(e => e.Code).ToHashSet();
        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateEmail)) || codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return AuthErrors.EmailTaken;
        }

        var fieldErrors = result.Errors
            .GroupBy(e => FieldFor(e.Code))
            .ToDictionary(group => group.Key, group => group.Select(e => e.Description).ToArray());

        return Error.Validation(AuthErrors.IdentityValidation.Code, AuthErrors.IdentityValidation.Description, fieldErrors);
    }

    private static string FieldFor(string identityErrorCode) => identityErrorCode switch
    {
        _ when identityErrorCode.StartsWith("Password", StringComparison.Ordinal) => "password",
        _ when identityErrorCode.Contains("Email", StringComparison.Ordinal) => "email",
        _ when identityErrorCode.Contains("UserName", StringComparison.Ordinal) => "email",
        _ => string.Empty
    };
}
