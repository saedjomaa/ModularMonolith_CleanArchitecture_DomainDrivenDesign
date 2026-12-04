namespace CourseHub.BuildingBlocks.Domain;

/// <summary>
/// DDD <b>value object</b> and the project's small <b>shared kernel</b>: an amount of money in the platform's
/// single currency. Value objects are immutable, have no identity, are equal when their values are equal
/// (a C# <c>record</c> gives that for free), and are always valid: you can only get one through
/// <see cref="Create"/>, which checks it.
/// <para>Context-specific limits (e.g. a course price between 0.01 and 1,000,000, CRS-07) stay in that context.</para>
/// </summary>
public sealed record Money
{
    public static readonly Error NotPositive =
        Error.Validation("Money.NotPositive", "An amount of money must be greater than zero.");

    private Money(decimal amount) => Amount = amount;

    /// <summary>The amount, rounded to 2 decimals.</summary>
    public decimal Amount { get; }

    public static Result<Money> Create(decimal amount)
    {
        if (amount <= 0)
        {
            return NotPositive;
        }

        return new Money(decimal.Round(amount, 2, MidpointRounding.AwayFromZero));
    }

    /// <summary>Rebuilds a value already validated before it was stored. For persistence only.</summary>
    public static Money FromStorage(decimal amount) => new(amount);

    public override string ToString() => Amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
}
