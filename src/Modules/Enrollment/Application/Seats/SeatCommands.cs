using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Application.Persistence;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Enrollment.Domain.Seats;

namespace CourseHub.Modules.Enrollment.Application.Seats;

internal interface IEnrollmentUnitOfWork : IUnitOfWork;

// ---------- Enroll in a course (ENR-02, ENR-03, ENR-05, ENR-06) ----------

internal sealed record EnrollInCourseCommand(Guid CourseId, Guid StudentId) : ICommand<EnrollResponse>;

/// <summary><c>Status</c> is "Pending" (seat taken, pay the invoice) or "Waitlisted" (with the position).</summary>
internal sealed record EnrollResponse(string Status, Guid? EnrollmentId, int? WaitlistPosition);

internal sealed class EnrollInCourseCommandHandler(ICourseSeatsRepository seats, IEnrollmentUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<EnrollInCourseCommand, EnrollResponse>
{
    public async Task<Result<EnrollResponse>> HandleAsync(EnrollInCourseCommand command, CancellationToken cancellationToken)
    {
        var courseSeats = await seats.GetByCourseIdAsync(new CourseId(command.CourseId), cancellationToken);
        if (courseSeats is null)
        {
            return EnrollmentErrors.CourseNotAvailable; // ENR-06: seats exist only once the course is published
        }

        var outcome = courseSeats.Enroll(new StudentId(command.StudentId), clock.GetUtcNow());
        if (outcome.IsFailure)
        {
            return outcome.Error;
        }

        // A concurrent enrollment on the same course makes this fail (rowversion): ENR-02 holds; the client retries.
        var saved = await unitOfWork.CommitAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return outcome.Value.IsWaitlisted
            ? new EnrollResponse("Waitlisted", null, outcome.Value.WaitlistPosition)
            : new EnrollResponse(EnrollmentStatus.Pending.ToString(), outcome.Value.Enrollment!.Id.Value, null);
    }
}

// ---------- Cancel my enrollment (ENR-01, ENR-04) ----------

internal sealed record CancelEnrollmentCommand(Guid EnrollmentId, Guid StudentId) : ICommand;

internal sealed class CancelEnrollmentCommandHandler(ICourseSeatsRepository seats, IEnrollmentUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<CancelEnrollmentCommand>
{
    public async Task<Result> HandleAsync(CancelEnrollmentCommand command, CancellationToken cancellationToken)
    {
        var enrollmentId = new EnrollmentId(command.EnrollmentId);
        var courseSeats = await seats.GetByEnrollmentIdAsync(enrollmentId, cancellationToken);
        if (courseSeats is null)
        {
            return EnrollmentErrors.EnrollmentNotFound;
        }

        var cancelled = courseSeats.Cancel(enrollmentId, new StudentId(command.StudentId), clock.GetUtcNow());
        return cancelled.IsSuccess ? await unitOfWork.CommitAsync(cancellationToken) : cancelled;
    }
}

// ---------- Leave a waitlist ----------

internal sealed record LeaveWaitlistCommand(Guid CourseId, Guid StudentId) : ICommand;

internal sealed class LeaveWaitlistCommandHandler(ICourseSeatsRepository seats, IEnrollmentUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<LeaveWaitlistCommand>
{
    public async Task<Result> HandleAsync(LeaveWaitlistCommand command, CancellationToken cancellationToken)
    {
        var courseSeats = await seats.GetByCourseIdAsync(new CourseId(command.CourseId), cancellationToken);
        if (courseSeats is null)
        {
            return EnrollmentErrors.NotOnWaitlist;
        }

        var left = courseSeats.LeaveWaitlist(new StudentId(command.StudentId), clock.GetUtcNow());
        return left.IsSuccess ? await unitOfWork.CommitAsync(cancellationToken) : left;
    }
}
