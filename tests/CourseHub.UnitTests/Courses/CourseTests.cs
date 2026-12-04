using CourseHub.Modules.Courses.Domain.Courses;

namespace CourseHub.UnitTests.Courses;

public class CourseTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly InstructorId Owner = new(Guid.NewGuid());

    private static Course NewDraft(decimal? price = 100m, int capacity = 10) =>
        Course.Create(
            Owner,
            CourseTitle.Create("DDD in .NET").Value,
            CourseDescription.CreateOptional("Aggregates, value objects, events").Value,
            CoursePrice.CreateOptional(price).Value,
            Capacity.Create(capacity).Value,
            Now).Value;

    [Fact]
    public void Create_starts_as_draft_without_events() // CRS-02
    {
        var course = NewDraft();

        course.Status.ShouldBe(CourseStatus.Draft);
        course.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Create_requires_an_instructor() // CRS-03
    {
        var result = Course.Create(
            new InstructorId(Guid.Empty), CourseTitle.Create("x").Value, null, null, Capacity.Create(1).Value, Now);

        result.Error.ShouldBe(CourseErrors.InstructorRequired);
    }

    [Fact]
    public void Publish_requires_a_price() // CRS-03
    {
        var course = NewDraft(price: null);

        course.Publish(Owner, Now).Error.ShouldBe(CourseErrors.PriceRequired);
    }

    [Fact]
    public void Publish_raises_CoursePublished()
    {
        var course = NewDraft();

        course.Publish(Owner, Now).IsSuccess.ShouldBeTrue();

        course.Status.ShouldBe(CourseStatus.Published);
        course.PublishedAt.ShouldBe(Now);
        course.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<CoursePublishedDomainEvent>();
    }

    [Fact]
    public void Publish_twice_fails()
    {
        var course = NewDraft();
        course.Publish(Owner, Now);

        course.Publish(Owner, Now).Error.ShouldBe(CourseErrors.AlreadyPublished);
    }

    [Fact]
    public void Only_the_owner_can_publish_or_update() // CRS-05
    {
        var course = NewDraft();
        var stranger = new InstructorId(Guid.NewGuid());

        course.Publish(stranger, Now).Error.ShouldBe(CourseErrors.NotOwner);
        course.Update(stranger, course.Title, null, course.Price, course.Capacity).Error.ShouldBe(CourseErrors.NotOwner);
    }

    [Fact]
    public void Published_course_must_keep_a_price() // CRS-08
    {
        var course = NewDraft();
        course.Publish(Owner, Now);

        course.Update(Owner, course.Title, null, null, course.Capacity).Error.ShouldBe(CourseErrors.PriceRequired);
    }

    [Fact]
    public void Updating_a_draft_raises_no_event_but_a_published_course_does()
    {
        var course = NewDraft();
        var newTitle = CourseTitle.Create("DDD, the hard parts").Value;

        course.Update(Owner, newTitle, null, course.Price, course.Capacity).IsSuccess.ShouldBeTrue();
        course.DomainEvents.ShouldBeEmpty();

        course.Publish(Owner, Now);
        course.ClearDomainEvents();
        course.Update(Owner, newTitle, null, course.Price, Capacity.Create(20).Value).IsSuccess.ShouldBeTrue();

        course.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<CourseDetailsChangedDomainEvent>();
    }

    [Fact]
    public void Draft_is_visible_only_to_its_owner() // CRS-06, CRS-09
    {
        var course = NewDraft();

        course.IsVisibleTo(Owner.Value).ShouldBeTrue();
        course.IsVisibleTo(Guid.NewGuid()).ShouldBeFalse();
        course.IsVisibleTo(null).ShouldBeFalse();

        course.Publish(Owner, Now);
        course.IsVisibleTo(null).ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1_000_000.01)]
    public void Price_out_of_range_is_invalid(double amount) => // CRS-07
        CoursePrice.CreateOptional((decimal)amount).Error.ShouldBe(CourseErrors.InvalidPrice);

    [Fact]
    public void Price_is_rounded_to_two_decimals() =>
        CoursePrice.CreateOptional(10.555m).Value!.Amount.ShouldBe(10.56m);

    [Theory]
    [InlineData(0)]
    [InlineData(10_001)]
    public void Capacity_out_of_range_is_invalid(int value) => // CRS-04
        Capacity.Create(value).Error.ShouldBe(CourseErrors.InvalidCapacity);

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Title_is_required(string? value) =>
        CourseTitle.Create(value).Error.ShouldBe(CourseErrors.InvalidTitle);

    [Fact]
    public void Value_objects_compare_by_value() =>
        CourseTitle.Create(" Same ").Value.ShouldBe(CourseTitle.Create("Same").Value);
}
