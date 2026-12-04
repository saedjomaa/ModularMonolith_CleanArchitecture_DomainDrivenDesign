using CourseHub.BuildingBlocks.Application.IntegrationEvents;

namespace CourseHub.Modules.Users.IntegrationEvents;

/*
 The Users context's PUBLISHED LANGUAGE: plain public records with primitive types only.
 Consumers (Enrollment, Notifications) keep their own local copy of the student's name and email from these.
*/

/// <summary>A new account was registered (student, or the seeded instructor).</summary>
public sealed record UserRegistered(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid UserId,
    string Email,
    string FullName) : IIntegrationEvent;

/// <summary>A user changed their profile. Carries the full current values, so consumers can simply overwrite.</summary>
public sealed record UserProfileUpdated(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid UserId,
    string Email,
    string FullName) : IIntegrationEvent;
