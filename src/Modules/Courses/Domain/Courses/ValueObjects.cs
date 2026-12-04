using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Courses.Domain.Courses;

internal readonly record struct CourseId(Guid Value)
{
    public static CourseId New() => new(Guid.CreateVersion7());
}

/// <summary>The owning instructor: a user id from the Users context, referenced by id only.</summary>
internal readonly record struct InstructorId(Guid Value)
{
    public bool IsEmpty => Value == Guid.Empty;
}

internal sealed record CourseTitle
{
    public const int MaxLength = 200;

    private CourseTitle(string value) => Value = value;

    public string Value { get; }

    public static Result<CourseTitle> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength)
        {
            return CourseErrors.InvalidTitle;
        }

        return new CourseTitle(trimmed);
    }

    public static CourseTitle FromStorage(string value) => new(value);
}

internal sealed record CourseDescription
{
    public const int MaxLength = 2000;

    private CourseDescription(string value) => Value = value;

    public string Value { get; }

    /// <summary>The description is optional: empty input gives <c>null</c>.</summary>
    public static Result<CourseDescription?> CreateOptional(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return Result.Success<CourseDescription?>(null);
        }

        if (trimmed.Length > MaxLength)
        {
            return Result.Failure<CourseDescription?>(CourseErrors.InvalidDescription);
        }

        return Result.Success<CourseDescription?>(new CourseDescription(trimmed));
    }

    public static CourseDescription FromStorage(string value) => new(value);
}

/// <summary>CRS-07: between 0.01 and 1,000,000, 2 decimals. No free courses.</summary>
internal sealed record CoursePrice
{
    public const double Min = 0.01;
    public const double Max = 1_000_000;

    private CoursePrice(decimal amount) => Amount = amount;

    public decimal Amount { get; }

    /// <summary>The price is optional while the course is a draft (CRS-03): no input gives <c>null</c>.</summary>
    public static Result<CoursePrice?> CreateOptional(decimal? amount)
    {
        if (amount is null)
        {
            return Result.Success<CoursePrice?>(null);
        }

        if (amount < (decimal)Min || amount > (decimal)Max)
        {
            return Result.Failure<CoursePrice?>(CourseErrors.InvalidPrice);
        }

        return Result.Success<CoursePrice?>(new CoursePrice(decimal.Round(amount.Value, 2, MidpointRounding.AwayFromZero)));
    }

    public static CoursePrice FromStorage(decimal amount) => new(amount);
}

/// <summary>CRS-04: the maximum number of seats taken (pending + confirmed); a positive whole number.</summary>
internal sealed record Capacity
{
    public const int Max = 10_000;

    private Capacity(int value) => Value = value;

    public int Value { get; }

    public static Result<Capacity> Create(int value)
    {
        if (value is < 1 or > Max)
        {
            return CourseErrors.InvalidCapacity;
        }

        return new Capacity(value);
    }

    public static Capacity FromStorage(int value) => new(value);
}

/// <summary>CRS-02: a course is a Draft until it is published.</summary>
internal enum CourseStatus
{
    Draft,
    Published
}
