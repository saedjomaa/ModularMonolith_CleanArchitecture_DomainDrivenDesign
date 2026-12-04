using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Application.Persistence;
using CourseHub.Modules.Notifications.Domain.Messages;

namespace CourseHub.Modules.Notifications.Application.Messages;

internal interface INotificationsUnitOfWork : IUnitOfWork;

/// <summary>PORT to the outside world (NTF-03). The adapter is a fake sender that only logs.</summary>
internal interface IMessageSender
{
    Task SendAsync(string toEmail, MessageContent content, CancellationToken cancellationToken);
}

/// <summary>Local copies of other contexts' data: recipients (from Users) and course titles (from Courses).</summary>
internal interface INotificationsDirectory
{
    Task SaveRecipientAsync(Recipient recipient, CancellationToken cancellationToken);

    Task<Recipient?> FindRecipientAsync(Guid userId, CancellationToken cancellationToken);

    Task SaveCourseTitleAsync(Guid courseId, string title, CancellationToken cancellationToken);

    Task<string?> FindCourseTitleAsync(Guid courseId, CancellationToken cancellationToken);
}

internal sealed record GetMyMessagesQuery(Guid UserId) : IQuery<IReadOnlyList<MessageDto>>;

internal sealed record MessageDto(Guid Id, string Kind, string Subject, string Body, Guid EnrollmentId, DateTimeOffset SentAt);
