using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Application.Persistence;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Courses.Domain.Courses;

namespace CourseHub.Modules.Courses.Application.Courses;

internal interface ICoursesUnitOfWork : IUnitOfWork;

/// <summary>Turns raw input into the domain's value objects (each validates itself).</summary>
internal sealed record CourseDetails(CourseTitle Title, CourseDescription? Description, CoursePrice? Price, Capacity Capacity)
{
    public static Result<CourseDetails> Parse(string title, string? description, decimal? price, int capacity)
    {
        var titleResult = CourseTitle.Create(title);
        var descriptionResult = CourseDescription.CreateOptional(description);
        var priceResult = CoursePrice.CreateOptional(price);
        var capacityResult = Capacity.Create(capacity);

        var invalid = Result.FirstFailureOrSuccess(titleResult, descriptionResult, priceResult, capacityResult);
        return invalid.IsFailure
            ? invalid.Error
            : new CourseDetails(titleResult.Value, descriptionResult.Value, priceResult.Value, capacityResult.Value);
    }
}

// ---------- Create a draft course (CRS-01, CRS-02) ----------

internal sealed record CreateCourseCommand(Guid InstructorId, string Title, string? Description, decimal? Price, int Capacity)
    : ICommand<CreateCourseResponse>;

internal sealed record CreateCourseResponse(Guid Id);

internal sealed class CreateCourseCommandHandler(ICourseRepository courses, ICoursesUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<CreateCourseCommand, CreateCourseResponse>
{
    public async Task<Result<CreateCourseResponse>> HandleAsync(CreateCourseCommand command, CancellationToken cancellationToken)
    {
        var details = CourseDetails.Parse(command.Title, command.Description, command.Price, command.Capacity);
        if (details.IsFailure)
        {
            return details.Error;
        }

        var (title, description, price, capacity) = details.Value;
        var course = Course.Create(new InstructorId(command.InstructorId), title, description, price, capacity, clock.GetUtcNow());
        if (course.IsFailure)
        {
            return course.Error;
        }

        courses.Add(course.Value);
        var saved = await unitOfWork.CommitAsync(cancellationToken);
        return saved.IsSuccess ? new CreateCourseResponse(course.Value.Id.Value) : saved.Error;
    }
}

// ---------- Update a course (CRS-05, CRS-08) ----------

internal sealed record UpdateCourseCommand(
    Guid CourseId, Guid InstructorId, string Title, string? Description, decimal? Price, int Capacity) : ICommand;

internal sealed class UpdateCourseCommandHandler(ICourseRepository courses, ICoursesUnitOfWork unitOfWork)
    : ICommandHandler<UpdateCourseCommand>
{
    public async Task<Result> HandleAsync(UpdateCourseCommand command, CancellationToken cancellationToken)
    {
        var details = CourseDetails.Parse(command.Title, command.Description, command.Price, command.Capacity);
        if (details.IsFailure)
        {
            return details;
        }

        var course = await courses.GetByIdAsync(new CourseId(command.CourseId), cancellationToken);
        if (course is null)
        {
            return CourseErrors.NotFound;
        }

        var (title, description, price, capacity) = details.Value;
        var updated = course.Update(new InstructorId(command.InstructorId), title, description, price, capacity);
        return updated.IsSuccess ? await unitOfWork.CommitAsync(cancellationToken) : updated;
    }
}

// ---------- Publish a course (CRS-03, CRS-05) ----------

internal sealed record PublishCourseCommand(Guid CourseId, Guid InstructorId) : ICommand;

internal sealed class PublishCourseCommandHandler(ICourseRepository courses, ICoursesUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<PublishCourseCommand>
{
    public async Task<Result> HandleAsync(PublishCourseCommand command, CancellationToken cancellationToken)
    {
        // 1. load the aggregate
        var course = await courses.GetByIdAsync(new CourseId(command.CourseId), cancellationToken);
        if (course is null)
        {
            return CourseErrors.NotFound;
        }

        // 2. call ONE domain method: the rules are inside it
        var published = course.Publish(new InstructorId(command.InstructorId), clock.GetUtcNow());

        // 3. commit: the course and the CoursePublished outbox row are saved together
        return published.IsSuccess ? await unitOfWork.CommitAsync(cancellationToken) : published;
    }
}
