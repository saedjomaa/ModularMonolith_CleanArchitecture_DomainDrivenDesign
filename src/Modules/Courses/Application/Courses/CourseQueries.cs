using CourseHub.BuildingBlocks.Application.Messaging;

namespace CourseHub.Modules.Courses.Application.Courses;

// Queries and their DTOs are declared here; the handlers (which need EF Core) are in Infrastructure/Queries.

/// <summary>CRS-06, CRS-09: a draft is returned only to its owner (404 for everyone else).</summary>
internal sealed record GetCourseQuery(Guid CourseId, Guid? ViewerId) : IQuery<CourseDetailsDto>;

internal sealed record CourseDetailsDto(
    Guid Id,
    string Title,
    string? Description,
    decimal? Price,
    int Capacity,
    string Status,
    Guid InstructorId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PublishedAt);

/// <summary>The instructor's own courses, drafts included.</summary>
internal sealed record GetMyCoursesQuery(Guid InstructorId) : IQuery<IReadOnlyList<CourseSummaryDto>>;

/// <summary>The public catalog: published courses only (CRS-06), newest first.</summary>
internal sealed record GetPublishedCoursesQuery(int Page, int PageSize) : IQuery<PagedCoursesDto>
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}

internal sealed record CourseSummaryDto(
    Guid Id,
    string Title,
    string Status,
    decimal? Price,
    int Capacity,
    Guid InstructorId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PublishedAt);

internal sealed record PagedCoursesDto(int Page, int PageSize, int TotalCount, IReadOnlyList<CourseSummaryDto> Items);
