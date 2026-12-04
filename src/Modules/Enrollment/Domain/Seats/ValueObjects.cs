using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Enrollment.Domain.Seats;

/*
 This context has its OWN CourseId, StudentId and InstructorId types. It does not share the Courses or
 Users types: each bounded context owns its model, and only ids (plain Guids) cross the boundary.
*/

internal readonly record struct CourseId(Guid Value);

internal readonly record struct StudentId(Guid Value);

internal readonly record struct InstructorId(Guid Value);

internal readonly record struct EnrollmentId(Guid Value)
{
    public static EnrollmentId New() => new(Guid.CreateVersion7());
}

internal readonly record struct WaitlistEntryId(Guid Value)
{
    public static WaitlistEntryId New() => new(Guid.CreateVersion7());
}

/// <summary>Maximum seats taken (Pending + Confirmed) for a course (ENR-02). Comes from the Courses context.</summary>
internal sealed record SeatCapacity
{
    private SeatCapacity(int value) => Value = value;

    public int Value { get; }

    public static Result<SeatCapacity> Create(int value) =>
        value < 1 ? EnrollmentErrors.InvalidCapacity : new SeatCapacity(value);

    public static SeatCapacity FromStorage(int value) => new(value);
}

/// <summary>ENR-01: Pending → Confirmed or Cancelled. No other transitions.</summary>
internal enum EnrollmentStatus
{
    Pending,
    Confirmed,
    Cancelled
}

/// <summary>Why an enrollment was cancelled (NTF-04, BIL-08, BIL-09).</summary>
internal enum CancellationReason
{
    StudentCancelled,
    PaymentFailed,
    PaymentExpired,
    Refunded
}
