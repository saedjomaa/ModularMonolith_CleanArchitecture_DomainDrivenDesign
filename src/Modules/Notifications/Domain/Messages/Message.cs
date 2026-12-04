using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Notifications.Domain.Messages;

/*
 Notifications is a GENERIC subdomain with a thin model: a logged message (NTF-02), its value objects,
 and one domain service (MessageComposer) that decides what to say.
*/

internal readonly record struct MessageId(Guid Value)
{
    public static MessageId New() => new(Guid.CreateVersion7());
}

internal readonly record struct EnrollmentId(Guid Value);

internal enum MessageKind
{
    EnrollmentConfirmed,
    EnrollmentCancelled
}

/// <summary>Who receives a message. In this context a student is just a recipient: id, name and email.</summary>
internal sealed record Recipient(Guid UserId, string FullName, string Email);

/// <summary>Subject and body, cut to the stored lengths.</summary>
internal sealed record MessageContent
{
    public const int SubjectMaxLength = 200;
    public const int BodyMaxLength = 4000;

    private MessageContent(string subject, string body)
    {
        Subject = subject;
        Body = body;
    }

    public string Subject { get; }

    public string Body { get; }

    public static MessageContent Of(string subject, string body) =>
        new(Cut(subject, SubjectMaxLength), Cut(body, BodyMaxLength));

    private static string Cut(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];
}

/// <summary>A sent message, kept in the message log (NTF-02). Aggregate root.</summary>
internal sealed class Message : AggregateRoot<MessageId>
{
    /// <summary>Required by EF Core.</summary>
    private Message()
    {
    }

    private Message(MessageKind kind, Recipient recipient, MessageContent content, EnrollmentId enrollmentId, DateTimeOffset sentAt)
        : base(MessageId.New())
    {
        Kind = kind;
        Recipient = recipient;
        Content = content;
        EnrollmentId = enrollmentId;
        SentAt = sentAt;
    }

    public MessageKind Kind { get; private set; }

    public Recipient Recipient { get; private set; } = null!;

    public MessageContent Content { get; private set; } = null!;

    public EnrollmentId EnrollmentId { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public static Message Record(MessageKind kind, Recipient recipient, MessageContent content, EnrollmentId enrollmentId, DateTimeOffset sentAt) =>
        new(kind, recipient, content, enrollmentId, sentAt);
}

internal interface IMessageRepository
{
    /// <summary>Was this kind of message already sent for this enrollment? (makes handlers idempotent)</summary>
    Task<bool> ExistsAsync(EnrollmentId enrollmentId, MessageKind kind, CancellationToken cancellationToken);

    void Add(Message message);
}
