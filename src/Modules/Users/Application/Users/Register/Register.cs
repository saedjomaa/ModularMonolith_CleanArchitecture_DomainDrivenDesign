using CourseHub.BuildingBlocks.Application.Auth;
using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Users.Application.Abstractions;
using CourseHub.Modules.Users.Domain.Users;

namespace CourseHub.Modules.Users.Application.Users.Register;

internal sealed record RegisterCommand(string Email, string Password, string FullName, string PhoneNumber)
    : ICommand<RegisterResponse>;

internal sealed record RegisterResponse(Guid Id, string Email);

/// <summary>Creates a student account and its profile (USR-01, USR-02, USR-03, USR-05).</summary>
internal sealed class RegisterCommandHandler(
    IIdentityService identity,
    IUserProfileRepository profiles,
    IUsersUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<RegisterCommand, RegisterResponse>
{
    public async Task<Result<RegisterResponse>> HandleAsync(RegisterCommand command, CancellationToken cancellationToken)
    {
        // Value objects validate themselves: if we have them, they are valid.
        var email = Email.Create(command.Email);
        var fullName = FullName.Create(command.FullName);
        var phoneNumber = PhoneNumber.Create(command.PhoneNumber);

        var invalid = Result.FirstFailureOrSuccess(email, fullName, phoneNumber);
        if (invalid.IsFailure)
        {
            return invalid.Error;
        }

        return await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var id = UserId.New();

            var account = await identity.CreateUserAsync(id, email.Value, command.Password, Roles.Student, cancellationToken);
            if (account.IsFailure)
            {
                return Result.Failure<RegisterResponse>(account.Error);
            }

            profiles.Add(UserProfile.Register(id, email.Value, fullName.Value, phoneNumber.Value, clock.GetUtcNow()));

            var saved = await unitOfWork.CommitAsync(cancellationToken);
            return saved.IsSuccess
                ? new RegisterResponse(id.Value, email.Value.Value)
                : Result.Failure<RegisterResponse>(saved.Error);
        }, cancellationToken);
    }
}
