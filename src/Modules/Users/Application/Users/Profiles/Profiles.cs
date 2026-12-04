using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Users.Application.Abstractions;
using CourseHub.Modules.Users.Domain.Users;

namespace CourseHub.Modules.Users.Application.Users.Profiles;

// ---------- Command: update my profile (USR-05) ----------

internal sealed record UpdateMyProfileCommand(Guid UserId, string FullName, string PhoneNumber) : ICommand;

internal sealed class UpdateMyProfileCommandHandler(IUserProfileRepository profiles, IUsersUnitOfWork unitOfWork)
    : ICommandHandler<UpdateMyProfileCommand>
{
    public async Task<Result> HandleAsync(UpdateMyProfileCommand command, CancellationToken cancellationToken)
    {
        var fullName = FullName.Create(command.FullName);
        var phoneNumber = PhoneNumber.Create(command.PhoneNumber);
        var invalid = Result.FirstFailureOrSuccess(fullName, phoneNumber);
        if (invalid.IsFailure)
        {
            return invalid;
        }

        var profile = await profiles.GetByIdAsync(new UserId(command.UserId), cancellationToken);
        if (profile is null)
        {
            return UserErrors.NotFound;
        }

        profile.Update(fullName.Value, phoneNumber.Value);
        return await unitOfWork.CommitAsync(cancellationToken);
    }
}

// ---------- Command: promote to instructor (USR-06) ----------

internal sealed record PromoteToInstructorCommand(Guid UserId) : ICommand;

internal sealed class PromoteToInstructorCommandHandler(IIdentityService identity) : ICommandHandler<PromoteToInstructorCommand>
{
    public Task<Result> HandleAsync(PromoteToInstructorCommand command, CancellationToken cancellationToken) =>
        identity.PromoteToInstructorAsync(new UserId(command.UserId), cancellationToken);
}

// ---------- Query: my profile ----------

internal sealed record GetMyProfileQuery(Guid UserId) : IQuery<UserProfileDto>;

internal sealed record UserProfileDto(
    Guid Id,
    string Email,
    string FullName,
    string PhoneNumber,
    DateTimeOffset RegisteredAt,
    IReadOnlyList<string> Roles);
