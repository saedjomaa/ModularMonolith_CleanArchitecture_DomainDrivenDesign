using CourseHub.BuildingBlocks.Application.IntegrationEvents;
using CourseHub.Modules.Courses.IntegrationEvents;
using CourseHub.Modules.Enrollment.IntegrationEvents;
using CourseHub.Modules.Notifications.Application.Messages;
using CourseHub.Modules.Notifications.Domain.Messages;
using CourseHub.Modules.Users.IntegrationEvents;

namespace CourseHub.Modules.Notifications.Application.IntegrationEventHandlers;

/*
 Notifications only CONSUMES. It builds its own view of the other contexts (recipients, course titles)
 from their events, then reacts to enrollment events by composing, sending and logging a message.
*/

internal sealed class RecipientHandler(INotificationsDirectory directory)
    : IIntegrationEventHandler<UserRegistered>, IIntegrationEventHandler<UserProfileUpdated>
{
    public Task HandleAsync(UserRegistered integrationEvent, CancellationToken cancellationToken) =>
        directory.SaveRecipientAsync(new Recipient(integrationEvent.UserId, integrationEvent.FullName, integrationEvent.Email), cancellationToken);

    public Task HandleAsync(UserProfileUpdated integrationEvent, CancellationToken cancellationToken) =>
        directory.SaveRecipientAsync(new Recipient(integrationEvent.UserId, integrationEvent.FullName, integrationEvent.Email), cancellationToken);
}

internal sealed class CourseTitleHandler(INotificationsDirectory directory)
    : IIntegrationEventHandler<CoursePublished>, IIntegrationEventHandler<CourseDetailsChanged>
{
    public Task HandleAsync(CoursePublished integrationEvent, CancellationToken cancellationToken) =>
        directory.SaveCourseTitleAsync(integrationEvent.CourseId, integrationEvent.Title, cancellationToken);

    public Task HandleAsync(CourseDetailsChanged integrationEvent, CancellationToken cancellationToken) =>
        directory.SaveCourseTitleAsync(integrationEvent.CourseId, integrationEvent.Title, cancellationToken);
}

/// <summary>NTF-01, NTF-04: tell the student about a confirmed or cancelled enrollment, and log it (NTF-02).</summary>
internal sealed class EnrollmentMessagesHandler(
    IMessageRepository messages,
    INotificationsDirectory directory,
    IMessageSender sender,
    INotificationsUnitOfWork unitOfWork,
    TimeProvider clock) : IIntegrationEventHandler<EnrollmentConfirmed>, IIntegrationEventHandler<EnrollmentCancelled>
{
    public Task HandleAsync(EnrollmentConfirmed integrationEvent, CancellationToken cancellationToken) =>
        SendAsync(
            MessageKind.EnrollmentConfirmed, integrationEvent.EnrollmentId, integrationEvent.StudentId, integrationEvent.CourseId,
            MessageComposer.Confirmation, cancellationToken);

    public Task HandleAsync(EnrollmentCancelled integrationEvent, CancellationToken cancellationToken)
    {
        var cause = Translate(integrationEvent.Reason);
        return SendAsync(
            MessageKind.EnrollmentCancelled, integrationEvent.EnrollmentId, integrationEvent.StudentId, integrationEvent.CourseId,
            (recipient, title) => MessageComposer.Cancellation(recipient, title, cause), cancellationToken);
    }

    /// <summary>Anti-corruption layer: Enrollment's published strings → our own enum.</summary>
    private static CancellationCause Translate(string reason) => reason switch
    {
        CancellationReasons.Refunded => CancellationCause.Refunded,
        CancellationReasons.PaymentFailed => CancellationCause.PaymentDeclined,
        CancellationReasons.PaymentExpired => CancellationCause.PaymentTimedOut,
        _ => CancellationCause.StudentCancelled
    };

    private async Task SendAsync(
        MessageKind kind,
        Guid enrollmentGuid,
        Guid studentId,
        Guid courseId,
        Func<Recipient, string, MessageContent> compose,
        CancellationToken cancellationToken)
    {
        var enrollmentId = new EnrollmentId(enrollmentGuid);
        if (await messages.ExistsAsync(enrollmentId, kind, cancellationToken))
        {
            return; // the same event handled twice
        }

        // The recipient arrives through UserRegistered; if not here yet, throwing makes the inbox retry later.
        var recipient = await directory.FindRecipientAsync(studentId, cancellationToken)
            ?? throw new InvalidOperationException($"Recipient {studentId} is not known yet.");
        var title = await directory.FindCourseTitleAsync(courseId, cancellationToken) ?? "your course";

        var content = compose(recipient, title);
        await sender.SendAsync(recipient.Email, content, cancellationToken); // NTF-03

        messages.Add(Message.Record(kind, recipient, content, enrollmentId, clock.GetUtcNow())); // NTF-02
        var saved = await unitOfWork.CommitAsync(cancellationToken);
        if (saved.IsFailure)
        {
            throw new InvalidOperationException(saved.Error.Description);
        }
    }
}
