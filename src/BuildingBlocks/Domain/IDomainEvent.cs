namespace CourseHub.BuildingBlocks.Domain;

/// <summary>
/// Something that happened inside one bounded context's model, named in the past tense
/// (<c>CoursePublishedDomainEvent</c>). It never leaves the module as is: the module maps the ones other
/// contexts care about to integration events (its published language).
/// </summary>
public interface IDomainEvent;
