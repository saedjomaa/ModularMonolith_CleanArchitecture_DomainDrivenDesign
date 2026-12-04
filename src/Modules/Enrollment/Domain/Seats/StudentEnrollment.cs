using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Enrollment.Domain.Seats;

/// <summary>
/// A student's claim on a seat. An <b>entity inside</b> the <see cref="CourseSeats"/> aggregate: it has its own
/// identity, but it is created and changed only through the root, so the seat count can never drift.
/// Its methods are <c>internal</c> to the domain for that reason.
/// </summary>
internal sealed class StudentEnrollment : Entity<EnrollmentId>
{
    /// <summary>Required by EF Core.</summary>
    private StudentEnrollment()
    {
    }

    private StudentEnrollment(CourseId courseId, StudentId studentId, bool promotedFromWaitlist, DateTimeOffset now)
        : base(EnrollmentId.New())
    {
        CourseId = courseId;
        StudentId = studentId;
        PromotedFromWaitlist = promotedFromWaitlist;
        Status = EnrollmentStatus.Pending;
        CreatedAt = now;
    }

    public CourseId CourseId { get; private set; }

    public StudentId StudentId { get; private set; }

    public EnrollmentStatus Status { get; private set; }

    public CancellationReason? CancellationReason { get; private set; }

    public bool PromotedFromWaitlist { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>Holds a seat (ENR-02): Pending or Confirmed.</summary>
    public bool IsActive => Status != EnrollmentStatus.Cancelled;

    internal static StudentEnrollment CreatePending(CourseId courseId, StudentId studentId, bool promotedFromWaitlist, DateTimeOffset now) =>
        new(courseId, studentId, promotedFromWaitlist, now);

    // ENR-01: only Pending → Confirmed.
    internal Result Confirm(DateTimeOffset now)
    {
        if (Status != EnrollmentStatus.Pending)
        {
            return EnrollmentErrors.InvalidTransition(Status, EnrollmentStatus.Confirmed);
        }

        Status = EnrollmentStatus.Confirmed;
        ConfirmedAt = now;
        return Result.Success();
    }

    // ENR-01: Pending or Confirmed → Cancelled.
    internal Result Cancel(CancellationReason reason, DateTimeOffset now)
    {
        if (Status == EnrollmentStatus.Cancelled)
        {
            return EnrollmentErrors.AlreadyCancelled;
        }

        Status = EnrollmentStatus.Cancelled;
        CancellationReason = reason;
        CancelledAt = now;
        return Result.Success();
    }
}

/// <summary>A student waiting for a seat (ENR-03). Entity inside <see cref="CourseSeats"/>.</summary>
internal sealed class WaitlistEntry : Entity<WaitlistEntryId>
{
    /// <summary>Required by EF Core.</summary>
    private WaitlistEntry()
    {
    }

    private WaitlistEntry(CourseId courseId, StudentId studentId, DateTimeOffset now)
        : base(WaitlistEntryId.New())
    {
        CourseId = courseId;
        StudentId = studentId;
        JoinedAt = now;
    }

    public CourseId CourseId { get; private set; }

    public StudentId StudentId { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    internal static WaitlistEntry Create(CourseId courseId, StudentId studentId, DateTimeOffset now) => new(courseId, studentId, now);
}
