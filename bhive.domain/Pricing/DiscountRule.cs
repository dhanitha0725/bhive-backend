namespace bhive.domain.Pricing;

public sealed record DiscountRule
{
    public static DiscountRule InitialAgencyRule { get; } = new(25_000m, 8m);

    public decimal Threshold { get; }
    public decimal Percentage { get; }

    public DiscountRule(decimal threshold, decimal percentage)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(threshold);
        ArgumentOutOfRangeException.ThrowIfNegative(percentage);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percentage, 100m);

        Threshold = threshold;
        Percentage = percentage;
    }

    public decimal Calculate(decimal subtotal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(subtotal);
        return subtotal > Threshold
            ? decimal.Round(subtotal * (Percentage / 100m), 2, MidpointRounding.AwayFromZero)
            : 0m;
    }
}
