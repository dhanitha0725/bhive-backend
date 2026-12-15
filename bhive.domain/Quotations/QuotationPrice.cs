using bhive.domain.Pricing;

namespace bhive.domain.Quotations;

public sealed record QuotationLine
{
    public decimal Quantity { get; }
    public decimal UnitPrice { get; }
    public decimal Total => decimal.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);

    public QuotationLine(decimal quantity, decimal unitPrice)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        ArgumentOutOfRangeException.ThrowIfNegative(unitPrice);
        Quantity = quantity;
        UnitPrice = unitPrice;
    }
}

public sealed record QuotationPrice
{
    public decimal Subtotal { get; }
    public DiscountRule? AppliedRule { get; }
    public decimal Discount { get; }
    public decimal Total => Subtotal - Discount;

    public QuotationPrice(IReadOnlyCollection<QuotationLine> lines, DiscountRule? rule)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0)
            throw new ArgumentException("A quotation requires at least one line.", nameof(lines));

        Subtotal = lines.Sum(line => line.Total);
        AppliedRule = rule;
        Discount = rule?.Calculate(Subtotal) ?? 0m;
    }
}
