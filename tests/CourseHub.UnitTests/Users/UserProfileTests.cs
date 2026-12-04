using CourseHub.Modules.Users.Domain.Users;

namespace CourseHub.UnitTests.Users;

public class UserProfileTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static UserProfile Register() =>
        UserProfile.Register(
            UserId.New(),
            Email.Create("student@coursehub.local").Value,
            FullName.Create("Sara Student").Value,
            PhoneNumber.Create("+970 590 000 000").Value,
            Now);

    [Fact]
    public void Register_raises_UserRegistered() // USR-01
    {
        Register().DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<UserRegisteredDomainEvent>();
    }

    [Fact]
    public void Update_with_the_same_values_raises_nothing() // USR-05
    {
        var profile = Register();
        profile.ClearDomainEvents();

        profile.Update(FullName.Create("Sara Student").Value, PhoneNumber.Create("+970 590 000 000").Value);

        profile.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Update_with_new_values_raises_UserProfileUpdated() // USR-05
    {
        var profile = Register();
        profile.ClearDomainEvents();

        profile.Update(FullName.Create("Sara S.").Value, profile.PhoneNumber);

        profile.FullName.Value.ShouldBe("Sara S.");
        profile.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<UserProfileUpdatedDomainEvent>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-an-email")]
    public void Invalid_email_is_rejected(string? value) =>
        Email.Create(value).Error.ShouldBe(UserErrors.InvalidEmail);

    [Theory]
    [InlineData("12")]
    [InlineData("phone")]
    public void Invalid_phone_is_rejected(string value) =>
        PhoneNumber.Create(value).Error.ShouldBe(UserErrors.InvalidPhoneNumber);
}
