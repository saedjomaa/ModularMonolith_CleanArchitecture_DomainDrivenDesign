using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Courses.Domain.Courses.Rules;

namespace CourseHub.Modules.Courses.Domain.Courses;

/*
 Courses is a SUPPORTING subdomain: needed and specific to us, with a few clear invariants.
 Every rule is a named IBusinessRule class (see Rules/), checked here with CheckRule(...).
 Each method's name comes from the ubiquitous language: Create, Update, Publish.
*/

/// <summary>A course offered by an instructor. Aggregate root; owns rules CRS-01 … CRS-08.</summary>
internal sealed class Course : AggregateRoot<CourseId>
{
    /// <summary>Required by EF Core.</summary>
    private Course()
    {
    }

    private Course(CourseId id, InstructorId instructorId, DateTimeOffset createdAt)
        : base(id)
    {
        InstructorId = instructorId;
        Status = CourseStatus.Draft; // CRS-02
        CreatedAt = createdAt;
    }

    public InstructorId InstructorId { get; private set; }

    public CourseTitle Title { get; private set; } = null!;

    public CourseDescription? Description { get; private set; }

    /// <summary>Null while not set yet: allowed only for drafts (CRS-03).</summary>
    public CoursePrice? Price { get; private set; }

    public Capacity Capacity { get; private set; } = null!;

    public CourseStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    /// <summary>Optimistic concurrency token (SQL Server rowversion).</summary>
    public byte[] RowVersion { get; private set; } = [];

    public bool IsPublished => Status == CourseStatus.Published;

    public static Result<Course> Create(
        InstructorId instructorId,
        CourseTitle title,
        CourseDescription? description,
        CoursePrice? price,
        Capacity capacity,
        DateTimeOffset now)
    {
        var rule = CheckRule(new CourseMustHaveInstructorRule(instructorId)); // CRS-03
        if (rule.IsFailure)
        {
            return rule.Error;
        }

        var course = new Course(CourseId.New(), instructorId, now)
        {
            Title = title,
            Description = description,
            Price = price,
            Capacity = capacity
        };

        return course;
    }

    /// <summary>Changes the details. Owner only (CRS-05); a published course stays editable but keeps its price (CRS-08).</summary>
    public Result Update(
        InstructorId actor,
        CourseTitle title,
        CourseDescription? description,
        CoursePrice? price,
        Capacity capacity)
    {
        var rules = Result.FirstFailureOrSuccess(
            CheckRule(new OnlyOwnerCanChangeCourseRule(InstructorId, actor)),
            CheckRule(new PublishedCourseMustKeepItsPriceRule(Status, price)));
        if (rules.IsFailure)
        {
            return rules;
        }

        Title = title;
        Description = description;
        Price = price;
        Capacity = capacity;

        // Other contexts care only once the course is published: they learn the rest from CoursePublished.
        if (IsPublished)
        {
            Raise(new CourseDetailsChangedDomainEvent(Id, Title, Price!, Capacity));
        }

        return Result.Success();
    }

    /// <summary>Publishes the course. Owner only (CRS-05); needs a price and an instructor (CRS-03).</summary>
    public Result Publish(InstructorId actor, DateTimeOffset now)
    {
        var rules = Result.FirstFailureOrSuccess(
            CheckRule(new OnlyOwnerCanChangeCourseRule(InstructorId, actor)),
            CheckRule(new CourseCanBePublishedOnlyOnceRule(Status)),
            CheckRule(new CourseMustHaveInstructorRule(InstructorId)),
            CheckRule(new CourseMustHavePriceToBePublishedRule(Price)));
        if (rules.IsFailure)
        {
            return rules;
        }

        Status = CourseStatus.Published;
        PublishedAt = now;
        Raise(new CoursePublishedDomainEvent(Id, InstructorId, Title, Price!, Capacity));
        return Result.Success();
    }

    /// <summary>CRS-06, CRS-09: a published course is visible to everyone, a draft only to its owner.</summary>
    public bool IsVisibleTo(Guid? userId) => IsPublished || (userId is { } id && id == InstructorId.Value);
}

internal sealed record CoursePublishedDomainEvent(
    CourseId CourseId, InstructorId InstructorId, CourseTitle Title, CoursePrice Price, Capacity Capacity) : IDomainEvent;

internal sealed record CourseDetailsChangedDomainEvent(
    CourseId CourseId, CourseTitle Title, CoursePrice Price, Capacity Capacity) : IDomainEvent;

internal interface ICourseRepository
{
    Task<Course?> GetByIdAsync(CourseId id, CancellationToken cancellationToken);

    void Add(Course course);
}
