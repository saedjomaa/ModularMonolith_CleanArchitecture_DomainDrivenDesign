using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Enrollment.Application.Seats;
using CourseHub.Modules.Enrollment.Domain.Seats;
using CourseHub.Modules.Enrollment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseHub.Modules.Enrollment.Infrastructure.Queries;

internal sealed class GetMyEnrollmentsQueryHandler(EnrollmentDbContext db) : IQueryHandler<GetMyEnrollmentsQuery, MyEnrollmentsDto>
{
    public async Task<Result<MyEnrollmentsDto>> HandleAsync(GetMyEnrollmentsQuery query, CancellationToken cancellationToken)
    {
        var studentId = new StudentId(query.StudentId);

        var enrollments = await db.Enrollments
            .AsNoTracking()
            .Where(e => e.StudentId == studentId)
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync(cancellationToken);

        // The waitlist position depends on the other waiting students, so read whole waitlists of those courses.
        var courseIds = await db.WaitlistEntries
            .Where(w => w.StudentId == studentId)
            .Select(w => w.CourseId)
            .ToListAsync(cancellationToken);

        var waitlists = await db.WaitlistEntries
            .AsNoTracking()
            .Where(w => courseIds.Contains(w.CourseId))
            .ToListAsync(cancellationToken);

        var myWaitlist = waitlists
            .GroupBy(w => w.CourseId)
            .Select(course =>
            {
                var ordered = course.OrderBy(w => w.JoinedAt).ThenBy(w => w.Id.Value).ToList();
                var mine = ordered.First(w => w.StudentId == studentId);
                return new MyWaitlistEntryDto(course.Key.Value, ordered.IndexOf(mine) + 1, mine.JoinedAt);
            })
            .ToList();

        return new MyEnrollmentsDto(
            [.. enrollments.Select(e => new MyEnrollmentDto(
                e.Id.Value, e.CourseId.Value, e.Status.ToString(), e.CancellationReason?.ToString(), e.PromotedFromWaitlist,
                e.CreatedAt, e.ConfirmedAt, e.CancelledAt))],
            myWaitlist);
    }
}

internal sealed class GetCourseStudentsQueryHandler(EnrollmentDbContext db) : IQueryHandler<GetCourseStudentsQuery, CourseStudentsDto>
{
    public async Task<Result<CourseStudentsDto>> HandleAsync(GetCourseStudentsQuery query, CancellationToken cancellationToken)
    {
        var courseId = new CourseId(query.CourseId);
        var seats = await db.CourseSeats
            .AsNoTracking()
            .Include(s => s.Enrollments)
            .Include(s => s.Waitlist)
            .FirstOrDefaultAsync(s => s.Id == courseId, cancellationToken);

        if (seats is null)
        {
            return EnrollmentErrors.CourseNotAvailable;
        }

        if (seats.InstructorId.Value != query.InstructorId)
        {
            return EnrollmentErrors.NotCourseOwner; // ENR-07
        }

        var active = seats.Enrollments.Where(e => e.IsActive).OrderBy(e => e.CreatedAt).ToList();
        var studentIds = active.Select(e => e.StudentId.Value).Concat(seats.Waitlist.Select(w => w.StudentId.Value)).ToList();
        var students = await db.Students
            .AsNoTracking()
            .Where(s => studentIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        return new CourseStudentsDto(
            seats.Id.Value,
            seats.Capacity.Value,
            seats.SeatsTaken,
            [.. active.Select(e => new CourseStudentDto(
                e.Id.Value, e.StudentId.Value,
                students.GetValueOrDefault(e.StudentId.Value)?.FullName,
                students.GetValueOrDefault(e.StudentId.Value)?.Email,
                e.Status.ToString(), e.CreatedAt))],
            [.. seats.Waitlist.Select((w, index) => new WaitingStudentDto(
                w.StudentId.Value, students.GetValueOrDefault(w.StudentId.Value)?.FullName, index + 1, w.JoinedAt))]);
    }
}
