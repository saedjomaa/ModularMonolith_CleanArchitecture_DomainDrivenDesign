namespace CourseHub.BuildingBlocks.Domain;

/// <summary>
/// A business rule as an object, named as a sentence in the ubiquitous language
/// (<c>CourseMustHavePriceToBePublishedRule</c>). Making rules explicit classes keeps them visible,
/// testable on their own, and easy to find by requirement id.
/// </summary>
public interface IBusinessRule
{
    /// <summary>The error returned when the rule is broken.</summary>
    Error Error { get; }

    bool IsBroken();
}
