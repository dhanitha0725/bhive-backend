using bhive.domain.Pricing;

namespace bhive.domain.Quotations;

public enum QuotationStatus
{
    Draft,
    Issued,
    Accepted,
    Declined,
    Expired
}

public sealed class Quotation
{
    public QuotationStatus Status { get; private set; } = QuotationStatus.Draft;
    public IReadOnlyList<QuotationLine> Lines { get; private set; }
    public QuotationPrice Price { get; private set; }

    public Quotation(IEnumerable<QuotationLine> lines, DiscountRule? rule)
    {
        ArgumentNullException.ThrowIfNull(lines);
        Lines = Array.AsReadOnly(lines.ToArray());
        Price = new QuotationPrice(Lines, rule);
    }

    public void ReviseDraft(IEnumerable<QuotationLine> lines, DiscountRule? rule)
    {
        RequireStatus(QuotationStatus.Draft);
        ArgumentNullException.ThrowIfNull(lines);
        var revisedLines = Array.AsReadOnly(lines.ToArray());
        var revisedPrice = new QuotationPrice(revisedLines, rule);

        Lines = revisedLines;
        Price = revisedPrice;
    }

    public void Issue() => Transition(QuotationStatus.Draft, QuotationStatus.Issued);

    public void Accept() => Transition(QuotationStatus.Issued, QuotationStatus.Accepted);

    public void Decline() => Transition(QuotationStatus.Issued, QuotationStatus.Declined);

    public void Expire() => Transition(QuotationStatus.Issued, QuotationStatus.Expired);

    private void Transition(QuotationStatus expected, QuotationStatus next)
    {
        RequireStatus(expected);
        Status = next;
    }

    private void RequireStatus(QuotationStatus expected)
    {
        if (Status != expected)
            throw new InvalidOperationException($"This operation requires a {expected} quotation. Current status is {Status}.");
    }
}
