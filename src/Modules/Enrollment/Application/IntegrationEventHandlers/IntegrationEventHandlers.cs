using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Billing.IntegrationEvents;
using CourseHub.Modules.Courses.IntegrationEvents;
using CourseHub.Modules.Enrollment.Application.Seats;
using CourseHub.Modules.Enrollment.Domain.Seats;
using CourseHub.Modules.Users.IntegrationEvents;

namespace CourseHub.Modules.Enrollment.Application.IntegrationEventHandlers;

/*
 ANTI-CORRUPTION LAYER. Other contexts speak their own language (CoursePublished, PaymentFailed, ...).
 These handlers translate each event into OUR language (open seats, cancel because of billing, ...) and call
 our aggregate. Our model never depends on theirs. Every handler is idempotent: the same event may arrive twice.
 A failed commit throws, so the inbox retries the message later.
*/

/// <summary>Local copy of the student names and emails (from the Users context), for ENR-07.</summary>
internal interface IStudentDirectory
{
    Task SaveAsync(Guid studentId, string fullName, string email, CancellationToken cancellationToken);
}

internal static class CommitOrThrow
{
    public static async Task RunAsync(IEnrollmentUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var saved = await unitOfWork.CommitAsync(cancellationToken);
        if (saved.IsFailure)
        {
            throw new InvalidOperationException($"{saved.Error.Code}: {saved.Error.Description}");
        }
    }
}

// ---------- From Courses ----------

/// <summary>ENR-06: a published course opens its seats.</summary>
internal sealed class CoursePublishedHandler(ICourseSeatsRepository seats, IEnrollmentUnitOfWork unitOfWork, TimeProvider clock)
    : IIntegrationEventHandler<CoursePublished>
{
    public async Task HandleAsync(CoursePublished integrationEvent, CancellationToken cancellationToken)
    {
        var courseId = new CourseId(integrationEvent.CourseId);
        if (await seats.GetByCourseIdAsync(courseId, cancellationToken) is not null)
        {
            return; // already opened
        }

        var capacity = SeatCapacity.Create(integrationEvent.Capacity);
        if (capacity.IsFailure)
        {
            throw new InvalidOperationException(capacity.Error.Description);
        }

        seats.Add(CourseSeats.Open(courseId, new InstructorId(integrationEvent.InstructorId), capacity.Value, clock.GetUtcNow()));
        await CommitOrThrow.RunAsync(unitOfWork, cancellationToken);
    }
}

/// <summary>CRS-08: a capacity change reaches the seats; a bigger capacity promotes waiting students (ENR-04).</summary>
internal sealed class CourseDetailsChangedHandler(ICourseSeatsRepository seats, IEnrollmentUnitOfWork unitOfWork, TimeProvider clock)
    : IIntegrationEventHandler<CourseDetailsChanged>
{
    public async Task HandleAsync(CourseDetailsChanged integrationEvent, CancellationToken cancellationToken)
    {
        var courseSeats = await seats.GetByCourseIdAsync(new CourseId(integrationEvent.CourseId), cancellationToken)
            ?? throw new InvalidOperationException($"Seats for course {integrationEvent.CourseId} are not open yet."); // retried

        var capacity = SeatCapacity.Create(integrationEvent.Capacity);
        if (capacity.IsFailure)
        {
            throw new InvalidOperationException(capacity.Error.Description);
        }

        courseSeats.ChangeCapacity(capacity.Value, clock.GetUtcNow());
        await CommitOrThrow.RunAsync(unitOfWork, cancellationToken);
    }
}

// ---------- From Users (local read model) ----------

internal sealed class UserRegisteredHandler(IStudentDirectory students) : IIntegrationEventHandler<UserRegistered>
{
    public Task HandleAsync(UserRegistered integrationEvent, CancellationToken cancellationToken) =>
        students.SaveAsync(integrationEvent.UserId, integrationEvent.FullName, integrationEvent.Email, cancellationToken);
}

internal sealed class UserProfileUpdatedHandler(IStudentDirectory students) : IIntegrationEventHandler<UserProfileUpdated>
{
    public Task HandleAsync(UserProfileUpdated integrationEvent, CancellationToken cancellationToken) =>
        students.SaveAsync(integrationEvent.UserId, integrationEvent.FullName, integrationEvent.Email, cancellationToken);
}

// ---------- From Billing (partnership) ----------

/// <summary>BIL-06: a successful payment confirms the enrollment.</summary>
internal sealed class PaymentSucceededHandler(ICourseSeatsRepository seats, IEnrollmentUnitOfWork unitOfWork, TimeProvider clock)
    : IIntegrationEventHandler<PaymentSucceeded>
{
    public async Task HandleAsync(PaymentSucceeded integrationEvent, CancellationToken cancellationToken)
    {
        var enrollmentId = new EnrollmentId(integrationEvent.EnrollmentId);
        var courseSeats = await seats.GetByEnrollmentIdAsync(enrollmentId, cancellationToken)
            ?? throw new InvalidOperationException($"Enrollment {integrationEvent.EnrollmentId} was not found.");

        var confirmed = courseSeats.Confirm(enrollmentId, clock.GetUtcNow());
        if (confirmed.IsFailure)
        {
            // e.g. the enrollment was cancelled meanwhile: nothing to confirm. Logged as the inbox error, not retried forever.
            throw new InvalidOperationException($"{confirmed.Error.Code}: {confirmed.Error.Description}");
        }

        await CommitOrThrow.RunAsync(unitOfWork, cancellationToken);
    }
}

/// <summary>BIL-08 / BIL-09: payment failed, expired or refunded → cancel and promote the waitlist (ENR-04).</summary>
internal sealed class BillingCancellationHandler(ICourseSeatsRepository seats, IEnrollmentUnitOfWork unitOfWork, TimeProvider clock)
    : IIntegrationEventHandler<PaymentFailed>, IIntegrationEventHandler<PaymentExpired>, IIntegrationEventHandler<RefundCompleted>
{
    public Task HandleAsync(PaymentFailed integrationEvent, CancellationToken cancellationToken) =>
        CancelAsync(integrationEvent.EnrollmentId, CancellationReason.PaymentFailed, cancellationToken);

    public Task HandleAsync(PaymentExpired integrationEvent, CancellationToken cancellationToken) =>
        CancelAsync(integrationEvent.EnrollmentId, CancellationReason.PaymentExpired, cancellationToken);

    public Task HandleAsync(RefundCompleted integrationEvent, CancellationToken cancellationToken) =>
        CancelAsync(integrationEvent.EnrollmentId, CancellationReason.Refunded, cancellationToken);

    private async Task CancelAsync(Guid id, CancellationReason reason, CancellationToken cancellationToken)
    {
        var enrollmentId = new EnrollmentId(id);
        var courseSeats = await seats.GetByEnrollmentIdAsync(enrollmentId, cancellationToken)
            ?? throw new InvalidOperationException($"Enrollment {id} was not found.");

        if (courseSeats.CancelBecauseOfBilling(enrollmentId, reason, clock.GetUtcNow()))
        {
            await CommitOrThrow.RunAsync(unitOfWork, cancellationToken);
        }
    }
}
