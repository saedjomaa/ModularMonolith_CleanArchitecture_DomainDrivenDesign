using CourseHub.Modules.Notifications.Domain.Messages;

namespace CourseHub.UnitTests.Notifications;

public class MessageComposerTests
{
    private static readonly Recipient Sara = new(Guid.NewGuid(), "Sara", "sara@coursehub.local");

    [Fact]
    public void Confirmation_names_the_student_and_the_course() // NTF-01
    {
        var content = MessageComposer.Confirmation(Sara, "DDD in .NET");

        content.Subject.ShouldContain("DDD in .NET");
        content.Body.ShouldContain("Hello Sara");
        content.Body.ShouldContain("confirmed");
    }

    [Theory]
    [InlineData(nameof(CancellationCause.StudentCancelled), "cancelled successfully")]
    [InlineData(nameof(CancellationCause.PaymentDeclined), "payment was declined")]
    [InlineData(nameof(CancellationCause.PaymentTimedOut), "time to pay ran out")]
    [InlineData(nameof(CancellationCause.Refunded), "refund was completed")]
    public void Cancellation_says_why(string cause, string expected) => // NTF-04 (string: the enum is internal)
        MessageComposer.Cancellation(Sara, "DDD", Enum.Parse<CancellationCause>(cause)).Body.ShouldContain(expected);

    [Fact]
    public void Long_subjects_are_cut_to_the_stored_length() =>
        MessageComposer.Confirmation(Sara, new string('x', 500)).Subject.Length.ShouldBe(MessageContent.SubjectMaxLength);
}
