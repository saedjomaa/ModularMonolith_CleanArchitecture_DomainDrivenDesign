using CourseHub.BuildingBlocks.Application.Messaging;

namespace CourseHub.Modules.Enrollment.Application.Seats;

internal sealed record GetMyEnrollmentsQuery(Guid StudentId) : IQuery<MyEnrollmentsDto>;

internal sealed record MyEnrollmentsDto(IReadOnlyList<MyEnrollmentDto> Enrollments, IReadOnlyList<MyWaitlistEntryDto> Waitlist);

internal sealed record MyEnrollmentDto(
    Guid EnrollmentId,
    Guid CourseId,
    string Status,
    string? CancellationReason,
    bool PromotedFromWaitlist,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt,
    DateTimeOffset? CancelledAt);

internal sealed record MyWaitlistEntryDto(Guid CourseId, int Position, DateTimeOffset JoinedAt);

/// <summary>ENR-07: the owning instructor lists the students of their course.</summary>
internal sealed record GetCourseStudentsQuery(Guid CourseId, Guid InstructorId) : IQuery<CourseStudentsDto>;

internal sealed record CourseStudentsDto(
    Guid CourseId,
    int Capacity,
    int SeatsTaken,
    IReadOnlyList<CourseStudentDto> Students,
    IReadOnlyList<WaitingStudentDto> Waitlist);

internal sealed record CourseStudentDto(
    Guid EnrollmentId,
    Guid StudentId,
    string? FullName,
    string? Email,
    string Status,
    DateTimeOffset EnrolledAt);

internal sealed record WaitingStudentDto(Guid StudentId, string? FullName, int Position, DateTimeOffset JoinedAt);
