using CourseHub.BuildingBlocks.Application.IntegrationEvents;

namespace CourseHub.Modules.Courses.IntegrationEvents;

/// <summary>
/// A course became visible and open for enrollment. Carries everything consumers keep locally:
/// Enrollment (owner, capacity), Billing (price), Notifications (title).
/// </summary>
public sealed record CoursePublished(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid CourseId,
    Guid InstructorId,
    string Title,
    decimal Price,
    int Capacity) : IIntegrationEvent;

/// <summary>A published course's details changed (CRS-08). Carries the full current values.</summary>
public sealed record CourseDetailsChanged(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid CourseId,
    string Title,
    decimal Price,
    int Capacity) : IIntegrationEvent;
