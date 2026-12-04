using System.Security.Claims;
using CourseHub.BuildingBlocks.Application.Persistence;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Users.Domain.Users;

namespace CourseHub.Modules.Users.Application.Abstractions;

/// <summary>
/// PORT to the identity provider (ASP.NET Core Identity), implemented in Infrastructure.
/// Application describes what it needs in its own terms; it never sees UserManager or IdentityResult.
/// </summary>
internal interface IIdentityService
{
    /// <summary>Creates the login account (USR-01, USR-02) with the given role (USR-03).</summary>
    Task<Result> CreateUserAsync(UserId id, Email email, string password, string role, CancellationToken cancellationToken);

    /// <summary>Checks email + password (and lockout) and returns the principal to sign in.</summary>
    Task<Result<ClaimsPrincipal>> CheckCredentialsAsync(string email, string password);

    /// <summary>Validates a refresh token and returns a principal with the user's current roles.</summary>
    Task<Result<ClaimsPrincipal>> RefreshAsync(string refreshToken);

    /// <summary>USR-06: replaces the Student role with Instructor.</summary>
    Task<Result> PromoteToInstructorAsync(UserId id, CancellationToken cancellationToken);
}

internal interface IUsersUnitOfWork : IUnitOfWork
{
    /// <summary>
    /// Runs <paramref name="work"/> in a database transaction, committed only when it succeeds.
    /// Needed because Identity saves the account itself, and the account and the profile must be saved together.
    /// </summary>
    Task<Result<T>> ExecuteInTransactionAsync<T>(Func<Task<Result<T>>> work, CancellationToken cancellationToken);
}

/// <summary>Errors of the identity port (not domain rules: authentication is a generic, technical concern).</summary>
internal static class AuthErrors
{
    public static readonly Error EmailTaken =
        Error.Conflict("Users.EmailTaken", "An account with this email already exists."); // USR-02

    public static readonly Error InvalidCredentials =
        Error.Unauthorized("Users.InvalidCredentials", "The email or password is incorrect.");

    public static readonly Error LockedOut =
        Error.Unauthorized("Users.LockedOut", "The account is temporarily locked after too many failed attempts.");

    public static readonly Error InvalidRefreshToken =
        Error.Unauthorized("Users.InvalidRefreshToken", "The refresh token is invalid, expired or revoked.");

    public static readonly Error AlreadyInstructor =
        Error.Conflict("Users.AlreadyInstructor", "The user is already an instructor."); // USR-06

    /// <summary>Representative error for documentation; the actual one carries the field errors.</summary>
    public static readonly Error IdentityValidation =
        Error.Validation("Users.IdentityValidation", "The email or password does not meet the requirements (e.g. password strength). See 'errors'.");
}
