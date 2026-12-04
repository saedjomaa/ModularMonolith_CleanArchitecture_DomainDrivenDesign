using System.Text.RegularExpressions;
using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Users.Domain.Users;

/// <summary>Strongly-typed id: a <c>UserId</c> can't be passed where a course id is expected.</summary>
internal readonly record struct UserId(Guid Value)
{
    public static UserId New() => new(Guid.CreateVersion7());
}

/// <summary>A person's full name (USR-05). Value object: immutable and always valid.</summary>
internal sealed record FullName
{
    public const int MaxLength = 200;

    private FullName(string value) => Value = value;

    public string Value { get; }

    public static Result<FullName> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength)
        {
            return UserErrors.InvalidFullName;
        }

        return new FullName(trimmed);
    }

    public static FullName FromStorage(string value) => new(value);
}

/// <summary>The email address, which is also the login name (USR-01).</summary>
internal sealed partial record Email
{
    public const int MaxLength = 256;

    private Email(string value) => Value = value;

    public string Value { get; }

    public static Result<Email> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength || !Shape().IsMatch(trimmed))
        {
            return UserErrors.InvalidEmail;
        }

        return new Email(trimmed);
    }

    public static Email FromStorage(string value) => new(value);

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex Shape();
}

/// <summary>A phone number (USR-05): digits, spaces, '+', '-', '(' and ')'.</summary>
internal sealed partial record PhoneNumber
{
    public const int MaxLength = 30;

    private PhoneNumber(string value) => Value = value;

    public string Value { get; }

    public static Result<PhoneNumber> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength || !Shape().IsMatch(trimmed))
        {
            return UserErrors.InvalidPhoneNumber;
        }

        return new PhoneNumber(trimmed);
    }

    public static PhoneNumber FromStorage(string value) => new(value);

    [GeneratedRegex(@"^\+?[0-9 ()\-]{6,30}$")]
    private static partial Regex Shape();
}
