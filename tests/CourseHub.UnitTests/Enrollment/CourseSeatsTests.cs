using CourseHub.Modules.Enrollment.Domain.Seats;

namespace CourseHub.UnitTests.Enrollment;

public class CourseSeatsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static CourseSeats Open(int capacity) =>
        CourseSeats.Open(new CourseId(Guid.NewGuid()), new InstructorId(Guid.NewGuid()), SeatCapacity.Create(capacity).Value, Now);

    private static StudentId NewStudent() => new(Guid.NewGuid());

    [Fact]
    public void Enroll_with_a_free_seat_creates_a_pending_enrollment() // ENR-01, ENR-02
    {
        var seats = Open(capacity: 1);

        var outcome = seats.Enroll(NewStudent(), Now).Value;

        outcome.IsWaitlisted.ShouldBeFalse();
        outcome.Enrollment!.Status.ShouldBe(EnrollmentStatus.Pending);
        seats.SeatsTaken.ShouldBe(1);
        seats.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<EnrollmentCreatedDomainEvent>();
    }

    [Fact]
    public void Enroll_when_full_joins_the_waitlist_in_order() // ENR-02, ENR-03
    {
        var seats = Open(capacity: 1);
        seats.Enroll(NewStudent(), Now);

        var second = seats.Enroll(NewStudent(), Now.AddMinutes(1)).Value;
        var third = seats.Enroll(NewStudent(), Now.AddMinutes(2)).Value;

        second.WaitlistPosition.ShouldBe(1);
        third.WaitlistPosition.ShouldBe(2);
        seats.SeatsTaken.ShouldBe(1);
    }

    [Fact]
    public void A_student_cannot_enroll_twice() // ENR-05
    {
        var seats = Open(capacity: 5);
        var student = NewStudent();
        seats.Enroll(student, Now);

        seats.Enroll(student, Now).Error.ShouldBe(EnrollmentErrors.AlreadyEnrolled);
    }

    [Fact]
    public void A_student_cannot_wait_twice() // ENR-05
    {
        var seats = Open(capacity: 1);
        seats.Enroll(NewStudent(), Now);
        var waiting = NewStudent();
        seats.Enroll(waiting, Now);

        seats.Enroll(waiting, Now).Error.ShouldBe(EnrollmentErrors.AlreadyWaitlisted);
    }

    [Fact]
    public void Cancelling_gives_the_seat_to_the_first_waiting_student() // ENR-04
    {
        var seats = Open(capacity: 1);
        var first = NewStudent();
        var enrollment = seats.Enroll(first, Now).Value.Enrollment!;
        var waiting1 = NewStudent();
        var waiting2 = NewStudent();
        seats.Enroll(waiting1, Now.AddMinutes(1));
        seats.Enroll(waiting2, Now.AddMinutes(2));
        seats.ClearDomainEvents();

        seats.Cancel(enrollment.Id, first, Now.AddMinutes(3)).IsSuccess.ShouldBeTrue();

        seats.SeatsTaken.ShouldBe(1);
        var promoted = seats.Enrollments.Single(e => e.StudentId == waiting1);
        promoted.Status.ShouldBe(EnrollmentStatus.Pending);
        promoted.PromotedFromWaitlist.ShouldBeTrue();
        seats.PositionOf(waiting2).ShouldBe(1);
        seats.DomainEvents.Select(e => e.GetType()).ShouldBe([typeof(EnrollmentCancelledDomainEvent), typeof(EnrollmentCreatedDomainEvent)]);
    }

    [Fact]
    public void Only_the_owner_can_cancel_their_enrollment()
    {
        var seats = Open(capacity: 1);
        var enrollment = seats.Enroll(NewStudent(), Now).Value.Enrollment!;

        seats.Cancel(enrollment.Id, NewStudent(), Now).Error.ShouldBe(EnrollmentErrors.EnrollmentNotFound);
    }

    [Fact]
    public void Confirm_is_idempotent() // BIL-06
    {
        var seats = Open(capacity: 1);
        var enrollment = seats.Enroll(NewStudent(), Now).Value.Enrollment!;
        seats.ClearDomainEvents();

        seats.Confirm(enrollment.Id, Now).IsSuccess.ShouldBeTrue();
        seats.Confirm(enrollment.Id, Now).IsSuccess.ShouldBeTrue();

        enrollment.Status.ShouldBe(EnrollmentStatus.Confirmed);
        seats.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<EnrollmentConfirmedDomainEvent>();
    }

    [Fact]
    public void Failed_payment_cancels_only_a_pending_enrollment() // BIL-08
    {
        var seats = Open(capacity: 1);
        var enrollment = seats.Enroll(NewStudent(), Now).Value.Enrollment!;
        seats.Confirm(enrollment.Id, Now);

        seats.CancelBecauseOfBilling(enrollment.Id, CancellationReason.PaymentFailed, Now).ShouldBeFalse();
        enrollment.Status.ShouldBe(EnrollmentStatus.Confirmed);
    }

    [Fact]
    public void Refund_cancels_a_confirmed_enrollment_once() // BIL-09
    {
        var seats = Open(capacity: 1);
        var enrollment = seats.Enroll(NewStudent(), Now).Value.Enrollment!;
        seats.Confirm(enrollment.Id, Now);

        seats.CancelBecauseOfBilling(enrollment.Id, CancellationReason.Refunded, Now).ShouldBeTrue();
        seats.CancelBecauseOfBilling(enrollment.Id, CancellationReason.Refunded, Now).ShouldBeFalse();

        enrollment.Status.ShouldBe(EnrollmentStatus.Cancelled);
        enrollment.CancellationReason.ShouldBe(CancellationReason.Refunded);
        seats.SeatsTaken.ShouldBe(0);
    }

    [Fact]
    public void A_bigger_capacity_promotes_waiting_students() // CRS-08, ENR-04
    {
        var seats = Open(capacity: 1);
        seats.Enroll(NewStudent(), Now);
        seats.Enroll(NewStudent(), Now.AddMinutes(1));
        seats.Enroll(NewStudent(), Now.AddMinutes(2));

        seats.ChangeCapacity(SeatCapacity.Create(3).Value, Now);

        seats.SeatsTaken.ShouldBe(3);
        seats.Waitlist.ShouldBeEmpty();
    }

    [Fact]
    public void Leaving_the_waitlist_requires_being_on_it()
    {
        var seats = Open(capacity: 1);

        seats.LeaveWaitlist(NewStudent(), Now).Error.ShouldBe(EnrollmentErrors.NotOnWaitlist);
    }
}
