using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Users.Domain.Users;

internal static class UserErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Users.NotFound", "The user was not found.");

    public static readonly Error InvalidFullName =
        Error.Validation("Users.InvalidFullName", $"Full name is required and must be at most {FullName.MaxLength} characters.", "fullName");

    public static readonly Error InvalidEmail =
        Error.Validation("Users.InvalidEmail", "A valid email address is required.", "email");

    public static readonly Error InvalidPhoneNumber =
        Error.Validation("Users.InvalidPhoneNumber", $"Phone number is required: 6 to {PhoneNumber.MaxLength} digits, spaces, '+', '-' or parentheses.", "phoneNumber");
}
