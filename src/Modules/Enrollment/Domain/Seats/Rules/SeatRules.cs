using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Enrollment.Domain.Seats.Rules;

/// <summary>ENR-05: a student can't hold more than one active enrollment in the same course.</summary>
internal sealed class StudentCannotHoldTwoActiveEnrollmentsRule(IEnumerable<StudentEnrollment> enrollments, StudentId studentId)
    : IBusinessRule
{
    public Error Error => EnrollmentErrors.AlreadyEnrolled;

    public bool IsBroken() => enrollments.Any(e => e.StudentId == studentId && e.IsActive);
}

/// <summary>ENR-05: a student can't be on the same course's waitlist twice.</summary>
internal sealed class StudentCannotWaitTwiceRule(IEnumerable<WaitlistEntry> waitlist, StudentId studentId) : IBusinessRule
{
    public Error Error => EnrollmentErrors.AlreadyWaitlisted;

    public bool IsBroken() => waitlist.Any(w => w.StudentId == studentId);
}
