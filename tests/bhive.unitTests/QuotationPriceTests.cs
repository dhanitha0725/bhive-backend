using bhive.domain.Pricing;
using bhive.domain.Quotations;
using Xunit;

namespace bhive.unitTests;

public class QuotationPriceTests
{
    [Theory]
    [InlineData(2499999, 0)]
    [InlineData(2500000, 0)]
    [InlineData(2500001, 200000)]
    public void Initial_discount_applies_only_above_threshold(int subtotalCents, int discountCents)
    {
        var price = new QuotationPrice([new(1, subtotalCents / 100m)], DiscountRule.InitialAgencyRule);
        Assert.Equal(discountCents / 100m, price.Discount);
    }

    [Fact]
    public void Prices_are_independent_of_other_company_settings()
    {
        QuotationLine[] lines = [new(2, 100_000), new(1, 50_000)];
        var quoted = new QuotationPrice(lines, DiscountRule.InitialAgencyRule);
        var custom = new QuotationPrice(lines, new DiscountRule(100_000, 10));
        var disabled = new QuotationPrice(lines, null);

        Assert.Equal(230_000m, quoted.Total);
        Assert.Equal(225_000m, custom.Total);
        Assert.Equal(250_000m, disabled.Total);
    }

    [Fact]
    public void Rounds_each_line_then_the_discount_to_two_places()
    {
        var price = new QuotationPrice([new(1, 1.005m), new(1, 2.004m)], new DiscountRule(0, 50));
        Assert.Equal(3.01m, price.Subtotal);
        Assert.Equal(1.51m, price.Discount);
        Assert.Equal(1.50m, price.Total);
    }

    [Fact]
    public void Rejects_invalid_lines_and_rules()
    {
        Assert.Throws<ArgumentException>(() => new QuotationPrice([], null));
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuotationLine(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuotationLine(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiscountRule(-1, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiscountRule(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiscountRule(0, 101));
    }
}
