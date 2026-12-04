using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Courses.Application.Courses;
using CourseHub.Modules.Courses.Domain.Courses;
using CourseHub.Modules.Courses.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseHub.Modules.Courses.Infrastructure.Queries;

/*
 Read side (CQRS). Queries read with AsNoTracking and project to DTOs: no repository, no domain methods.
 (Filtering uses whole value objects / enums, which EF can translate; the DTO mapping runs after loading.)
*/

internal sealed class GetCourseQueryHandler(CoursesDbContext db) : IQueryHandler<GetCourseQuery, CourseDetailsDto>
{
    public async Task<Result<CourseDetailsDto>> HandleAsync(GetCourseQuery query, CancellationToken cancellationToken)
    {
        var id = new CourseId(query.CourseId);
        var course = await db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (course is null || !course.IsVisibleTo(query.ViewerId))
        {
            return CourseErrors.NotFound; // a draft's existence is not revealed (CRS-09)
        }

        return new CourseDetailsDto(
            course.Id.Value, course.Title.Value, course.Description?.Value, course.Price?.Amount, course.Capacity.Value,
            course.Status.ToString(), course.InstructorId.Value, course.CreatedAt, course.PublishedAt);
    }
}

internal sealed class GetMyCoursesQueryHandler(CoursesDbContext db) : IQueryHandler<GetMyCoursesQuery, IReadOnlyList<CourseSummaryDto>>
{
    public async Task<Result<IReadOnlyList<CourseSummaryDto>>> HandleAsync(GetMyCoursesQuery query, CancellationToken cancellationToken)
    {
        var instructorId = new InstructorId(query.InstructorId);
        var courses = await db.Courses
            .AsNoTracking()
            .Where(c => c.InstructorId == instructorId)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CourseSummaryDto>>([.. courses.Select(CourseMapping.ToSummary)]);
    }
}

internal sealed class GetPublishedCoursesQueryHandler(CoursesDbContext db) : IQueryHandler<GetPublishedCoursesQuery, PagedCoursesDto>
{
    public async Task<Result<PagedCoursesDto>> HandleAsync(GetPublishedCoursesQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, GetPublishedCoursesQuery.MaxPageSize);

        var published = db.Courses.AsNoTracking().Where(c => c.Status == CourseStatus.Published);
        var total = await published.CountAsync(cancellationToken);
        var courses = await published
            .OrderByDescending(c => c.PublishedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedCoursesDto(page, pageSize, total, [.. courses.Select(CourseMapping.ToSummary)]);
    }
}

internal static class CourseMapping
{
    public static CourseSummaryDto ToSummary(Course course) => new(
        course.Id.Value, course.Title.Value, course.Status.ToString(), course.Price?.Amount, course.Capacity.Value,
        course.InstructorId.Value, course.CreatedAt, course.PublishedAt);
}
