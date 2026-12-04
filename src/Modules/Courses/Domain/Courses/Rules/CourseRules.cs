using CourseHub.BuildingBlocks.Domain;

namespace CourseHub.Modules.Courses.Domain.Courses.Rules;

/*
 Each business rule is a small class named as a sentence. Reading the file names of this folder
 tells you the rules of the Courses context without reading any method.
*/

/// <summary>CRS-03: a course can't be published without a price.</summary>
internal sealed class CourseMustHavePriceToBePublishedRule(CoursePrice? price) : IBusinessRule
{
    public Error Error => CourseErrors.PriceRequired;

    public bool IsBroken() => price is null;
}

/// <summary>CRS-03: a course needs an instructor.</summary>
internal sealed class CourseMustHaveInstructorRule(InstructorId instructorId) : IBusinessRule
{
    public Error Error => CourseErrors.InstructorRequired;

    public bool IsBroken() => instructorId.IsEmpty;
}

/// <summary>CRS-05: only the owning instructor can change or publish a course.</summary>
internal sealed class OnlyOwnerCanChangeCourseRule(InstructorId owner, InstructorId actor) : IBusinessRule
{
    public Error Error => CourseErrors.NotOwner;

    public bool IsBroken() => owner != actor;
}

/// <summary>CRS-08 (with CRS-03): a published course stays editable, but can't lose its price.</summary>
internal sealed class PublishedCourseMustKeepItsPriceRule(CourseStatus status, CoursePrice? newPrice) : IBusinessRule
{
    public Error Error => CourseErrors.PriceRequired;

    public bool IsBroken() => status == CourseStatus.Published && newPrice is null;
}

internal sealed class CourseCanBePublishedOnlyOnceRule(CourseStatus status) : IBusinessRule
{
    public Error Error => CourseErrors.AlreadyPublished;

    public bool IsBroken() => status == CourseStatus.Published;
}
