using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Users.Domain.Users;

/*
 Users is a GENERIC subdomain: identity is a solved problem, so passwords, tokens and roles are left to
 ASP.NET Core Identity in the Infrastructure layer. The domain keeps only what is ours: the profile (USR-05).
 The profile's id is the same as the Identity user's id.
*/

/// <summary>A registered person's profile (student or instructor). Aggregate root.</summary>
internal sealed class UserProfile : AggregateRoot<UserId>
{
    /// <summary>Required by EF Core.</summary>
    private UserProfile()
    {
    }

    private UserProfile(UserId id, Email email, FullName fullName, PhoneNumber phoneNumber, DateTimeOffset registeredAt)
        : base(id)
    {
        Email = email;
        FullName = fullName;
        PhoneNumber = phoneNumber;
        RegisteredAt = registeredAt;
    }

    public Email Email { get; private set; } = null!;

    public FullName FullName { get; private set; } = null!;

    public PhoneNumber PhoneNumber { get; private set; } = null!;

    public DateTimeOffset RegisteredAt { get; private set; }

    /// <summary>USR-01, USR-05. The value objects are already valid, so registering can't fail here.</summary>
    public static UserProfile Register(UserId id, Email email, FullName fullName, PhoneNumber phoneNumber, DateTimeOffset now)
    {
        var profile = new UserProfile(id, email, fullName, phoneNumber, now);
        profile.Raise(new UserRegisteredDomainEvent(id, email, fullName));
        return profile;
    }

    /// <summary>USR-05: the full name and phone number can change; the email (login name) can't.</summary>
    public void Update(FullName fullName, PhoneNumber phoneNumber)
    {
        if (fullName == FullName && phoneNumber == PhoneNumber)
        {
            return; // value objects compare by value: nothing changed, nothing to announce
        }

        FullName = fullName;
        PhoneNumber = phoneNumber;
        Raise(new UserProfileUpdatedDomainEvent(Id, Email, FullName));
    }
}

internal sealed record UserRegisteredDomainEvent(UserId UserId, Email Email, FullName FullName) : IDomainEvent;

internal sealed record UserProfileUpdatedDomainEvent(UserId UserId, Email Email, FullName FullName) : IDomainEvent;

/// <summary>Repository: one per aggregate root. The domain says WHAT it needs; Infrastructure says HOW.</summary>
internal interface IUserProfileRepository
{
    Task<UserProfile?> GetByIdAsync(UserId id, CancellationToken cancellationToken);

    void Add(UserProfile profile);
}
