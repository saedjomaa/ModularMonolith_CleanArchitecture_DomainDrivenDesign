using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Enrollment.Domain.Seats;

internal static class EnrollmentErrors
{
    public static readonly Error CourseNotAvailable =
        Error.NotFound("Enrollment.CourseNotAvailable", "The course was not found or is not published."); // ENR-06

    public static readonly Error AlreadyEnrolled =
        Error.Conflict("Enrollment.AlreadyEnrolled", "You already have an active enrollment in this course."); // ENR-05

    public static readonly Error AlreadyWaitlisted =
        Error.Conflict("Enrollment.AlreadyWaitlisted", "You are already on the waitlist for this course."); // ENR-05

    public static readonly Error EnrollmentNotFound =
        Error.NotFound("Enrollment.NotFound", "The enrollment was not found.");

    public static readonly Error AlreadyCancelled =
        Error.Conflict("Enrollment.AlreadyCancelled", "The enrollment is already cancelled."); // ENR-01

    public static readonly Error NotOnWaitlist =
        Error.NotFound("Enrollment.NotOnWaitlist", "You are not on the waitlist for this course.");

    public static readonly Error NotCourseOwner =
        Error.Forbidden("Enrollment.NotCourseOwner", "Only the instructor who owns this course can see its students."); // ENR-07

    public static readonly Error InvalidCapacity =
        Error.Validation("Enrollment.InvalidCapacity", "Capacity must be a positive whole number.");

    /// <summary>Representative error for documentation; <see cref="InvalidTransition"/> returns it with details.</summary>
    public static readonly Error InvalidTransitionDoc =
        Error.Conflict("Enrollment.InvalidTransition", "The enrollment cannot move to the requested status."); // ENR-01

    public static Error InvalidTransition(EnrollmentStatus from, EnrollmentStatus to) =>
        Error.Conflict(InvalidTransitionDoc.Code, $"An enrollment cannot move from {from} to {to}.");
}
