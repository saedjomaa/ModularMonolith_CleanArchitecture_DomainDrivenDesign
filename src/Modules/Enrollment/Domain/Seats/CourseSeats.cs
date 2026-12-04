using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Enrollment.Domain.Seats.Rules;

namespace CourseHub.Modules.Enrollment.Domain.Seats;

/*
 Enrollment is the CORE subdomain. Why is CourseSeats one (big) aggregate holding ALL enrollments and the
 waitlist of a course?
 Because ENR-02 (never more seats than capacity) and ENR-04 (the first waiting student takes a freed seat)
 are invariants across all seats of a course. Only one aggregate, saved in one transaction with a
 rowversion, can guarantee them even when two students enroll at the same moment.
 An "Enrollment per student" aggregate would be smaller, but would need a seat counter somewhere else and
 could overbook.
*/

/// <summary>The seats of one course: capacity, enrollments and FIFO waitlist. Aggregate root (id = the course id).</summary>
internal sealed class CourseSeats : AggregateRoot<CourseId>
{
    private readonly List<StudentEnrollment> _enrollments = [];
    private readonly List<WaitlistEntry> _waitlist = [];

    /// <summary>Required by EF Core.</summary>
    private CourseSeats()
    {
    }

    private CourseSeats(CourseId courseId, InstructorId instructorId, SeatCapacity capacity, DateTimeOffset now)
        : base(courseId)
    {
        InstructorId = instructorId;
        Capacity = capacity;
        UpdatedAt = now;
    }

    /// <summary>The course owner (ENR-07), copied from the Courses context.</summary>
    public InstructorId InstructorId { get; private set; }

    public SeatCapacity Capacity { get; private set; } = null!;

    /// <summary>Pending + Confirmed enrollments. Kept as a column so the rule is cheap and visible in the data.</summary>
    public int SeatsTaken { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Changed on every change, so the row is always updated and its rowversion catches concurrent writes.</summary>
    public long Version { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<StudentEnrollment> Enrollments => _enrollments.AsReadOnly();

    /// <summary>First in, first out (ENR-03).</summary>
    public IReadOnlyList<WaitlistEntry> Waitlist => [.. _waitlist.OrderBy(w => w.JoinedAt).ThenBy(w => w.Id.Value)];

    public bool HasFreeSeat => SeatsTaken < Capacity.Value;

    /// <summary>ENR-06: seats exist only for a published course; they are opened when Courses publishes it.</summary>
    public static CourseSeats Open(CourseId courseId, InstructorId instructorId, SeatCapacity capacity, DateTimeOffset now) =>
        new(courseId, instructorId, capacity, now);

    /// <summary>Takes a seat if one is free (ENR-02), otherwise joins the waitlist (ENR-03).</summary>
    public Result<EnrollOutcome> Enroll(StudentId studentId, DateTimeOffset now)
    {
        var rules = Result.FirstFailureOrSuccess(
            CheckRule(new StudentCannotHoldTwoActiveEnrollmentsRule(_enrollments, studentId)), // ENR-05
            CheckRule(new StudentCannotWaitTwiceRule(_waitlist, studentId)));                  // ENR-05
        if (rules.IsFailure)
        {
            return rules.Error;
        }

        Touch(now);

        if (HasFreeSeat)
        {
            return EnrollOutcome.Enrolled(AddPendingEnrollment(studentId, promotedFromWaitlist: false, now));
        }

        _waitlist.Add(WaitlistEntry.Create(Id, studentId, now));
        return EnrollOutcome.Waitlisted(PositionOf(studentId)!.Value);
    }

    /// <summary>The student cancels their own enrollment; the seat goes to the first waiting student (ENR-04).</summary>
    public Result Cancel(EnrollmentId enrollmentId, StudentId studentId, DateTimeOffset now)
    {
        var enrollment = _enrollments.FirstOrDefault(e => e.Id == enrollmentId && e.StudentId == studentId);
        if (enrollment is null)
        {
            return EnrollmentErrors.EnrollmentNotFound;
        }

        return CancelAndPromote(enrollment, CancellationReason.StudentCancelled, now);
    }

    /// <summary>BIL-06: a successful payment confirms the enrollment. Idempotent (the event may arrive twice).</summary>
    public Result Confirm(EnrollmentId enrollmentId, DateTimeOffset now)
    {
        var enrollment = _enrollments.FirstOrDefault(e => e.Id == enrollmentId);
        if (enrollment is null)
        {
            return EnrollmentErrors.EnrollmentNotFound;
        }

        if (enrollment.Status == EnrollmentStatus.Confirmed)
        {
            return Result.Success();
        }

        var confirmed = enrollment.Confirm(now);
        if (confirmed.IsFailure)
        {
            return confirmed;
        }

        Touch(now);
        Raise(new EnrollmentConfirmedDomainEvent(enrollment.Id, Id, enrollment.StudentId));
        return Result.Success();
    }

    /// <summary>
    /// BIL-08 / BIL-09: a failed or expired payment cancels a Pending enrollment; a refund cancels an active one.
    /// Returns false when there is nothing to cancel (already cancelled: the same event handled twice).
    /// </summary>
    public bool CancelBecauseOfBilling(EnrollmentId enrollmentId, CancellationReason reason, DateTimeOffset now)
    {
        if (reason == CancellationReason.StudentCancelled)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Use Cancel for a student's own cancellation.");
        }

        var enrollment = _enrollments.FirstOrDefault(e => e.Id == enrollmentId && e.IsActive);
        if (enrollment is null || (reason != CancellationReason.Refunded && enrollment.Status != EnrollmentStatus.Pending))
        {
            return false;
        }

        CancelAndPromote(enrollment, reason, now);
        return true;
    }

    public Result LeaveWaitlist(StudentId studentId, DateTimeOffset now)
    {
        var entry = _waitlist.FirstOrDefault(w => w.StudentId == studentId);
        if (entry is null)
        {
            return EnrollmentErrors.NotOnWaitlist;
        }

        _waitlist.Remove(entry);
        Touch(now);
        return Result.Success();
    }

    /// <summary>The course's capacity changed (CRS-08). A bigger capacity promotes waiting students.</summary>
    public void ChangeCapacity(SeatCapacity capacity, DateTimeOffset now)
    {
        if (capacity == Capacity)
        {
            return;
        }

        Capacity = capacity;
        Touch(now);
        PromoteFromWaitlist(now);
    }

    public int? PositionOf(StudentId studentId)
    {
        var index = Waitlist.ToList().FindIndex(w => w.StudentId == studentId);
        return index < 0 ? null : index + 1;
    }

    private Result CancelAndPromote(StudentEnrollment enrollment, CancellationReason reason, DateTimeOffset now)
    {
        var cancelled = enrollment.Cancel(reason, now);
        if (cancelled.IsFailure)
        {
            return cancelled;
        }

        SeatsTaken--;
        Touch(now);
        Raise(new EnrollmentCancelledDomainEvent(enrollment.Id, Id, enrollment.StudentId, reason));

        PromoteFromWaitlist(now); // ENR-04
        return Result.Success();
    }

    // ENR-04: first in, first out, while seats are free.
    private void PromoteFromWaitlist(DateTimeOffset now)
    {
        while (HasFreeSeat && Waitlist.FirstOrDefault() is { } next)
        {
            _waitlist.Remove(next);
            AddPendingEnrollment(next.StudentId, promotedFromWaitlist: true, now);
        }
    }

    private StudentEnrollment AddPendingEnrollment(StudentId studentId, bool promotedFromWaitlist, DateTimeOffset now)
    {
        var enrollment = StudentEnrollment.CreatePending(Id, studentId, promotedFromWaitlist, now);
        _enrollments.Add(enrollment);
        SeatsTaken++;
        Raise(new EnrollmentCreatedDomainEvent(enrollment.Id, Id, studentId, promotedFromWaitlist));
        return enrollment;
    }

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now;
        Version++;
    }
}

/// <summary>What <see cref="CourseSeats.Enroll"/> did: took a seat, or joined the waitlist at a position.</summary>
internal sealed record EnrollOutcome(StudentEnrollment? Enrollment, int? WaitlistPosition)
{
    public bool IsWaitlisted => Enrollment is null;

    public static EnrollOutcome Enrolled(StudentEnrollment enrollment) => new(enrollment, null);

    public static EnrollOutcome Waitlisted(int position) => new(null, position);
}

internal sealed record EnrollmentCreatedDomainEvent(
    EnrollmentId EnrollmentId, CourseId CourseId, StudentId StudentId, bool PromotedFromWaitlist) : IDomainEvent;

internal sealed record EnrollmentConfirmedDomainEvent(EnrollmentId EnrollmentId, CourseId CourseId, StudentId StudentId) : IDomainEvent;

internal sealed record EnrollmentCancelledDomainEvent(
    EnrollmentId EnrollmentId, CourseId CourseId, StudentId StudentId, CancellationReason Reason) : IDomainEvent;

internal interface ICourseSeatsRepository
{
    Task<CourseSeats?> GetByCourseIdAsync(CourseId courseId, CancellationToken cancellationToken);

    Task<CourseSeats?> GetByEnrollmentIdAsync(EnrollmentId enrollmentId, CancellationToken cancellationToken);

    void Add(CourseSeats seats);
}
