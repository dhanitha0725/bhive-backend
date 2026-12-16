using bhive.domain.Pricing;
using bhive.domain.Quotations;

namespace bhive.domain.Invoicing;

public sealed class Invoice
{
    private readonly List<InvoiceFee> fees = [];
    private decimal feeTotal;

    public IReadOnlyList<QuotationLine> ServiceLines { get; }
    public QuotationPrice ServicePrice { get; }
    public IReadOnlyList<InvoiceFee> Fees { get; }
    public decimal FeeTotal => feeTotal;
    public decimal Total => ServicePrice.Total + FeeTotal;
    public DateOnly? IssuedOn { get; private set; }
    public DateOnly? DueOn { get; private set; }
    public bool IsIssued => IssuedOn.HasValue;

    private Invoice(IReadOnlyList<QuotationLine> serviceLines, QuotationPrice servicePrice)
    {
        ServiceLines = serviceLines;
        ServicePrice = servicePrice;
        Fees = fees.AsReadOnly();
    }

    public static Invoice FromAcceptedQuotation(Quotation quotation)
    {
        ArgumentNullException.ThrowIfNull(quotation);
        if (quotation.Status != QuotationStatus.Accepted)
            throw new InvalidOperationException("An invoice requires an accepted quotation.");

        return new Invoice(quotation.Lines, quotation.Price);
    }

    public static Invoice CreateDirect(IEnumerable<QuotationLine> lines, DiscountRule? rule)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var serviceLines = Array.AsReadOnly(lines.ToArray());
        return new Invoice(serviceLines, new QuotationPrice(serviceLines, rule));
    }

    public void AddFee(InvoiceFee fee)
    {
        RequireDraft();
        ArgumentNullException.ThrowIfNull(fee);
        var revisedFeeTotal = feeTotal + fee.Amount;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(revisedFeeTotal, decimal.MaxValue - ServicePrice.Total);

        fees.Add(fee);
        feeTotal = revisedFeeTotal;
    }

    public void Issue(DateOnly issuedOn, DateOnly dueOn)
    {
        RequireDraft();
        ArgumentOutOfRangeException.ThrowIfLessThan(dueOn, issuedOn);

        IssuedOn = issuedOn;
        DueOn = dueOn;
    }

    private void RequireDraft()
    {
        if (IsIssued)
            throw new InvalidOperationException("An issued invoice cannot be changed.");
    }
}
