using bhive.domain.Invoicing;
using bhive.domain.Pricing;
using bhive.domain.Quotations;
using Xunit;

namespace bhive.unitTests;

public class QuotationAndInvoiceTests
{
    [Fact]
    public void Draft_can_be_revised_and_issue_freezes_its_lines_and_price()
    {
        QuotationLine[] lines = [new(1, 250_000m)];
        var quotation = new Quotation([new(1, 100_000m)], null);
        quotation.ReviseDraft(lines, new DiscountRule(25_000m, 8m));
        lines[0] = new QuotationLine(1, 1m);
        quotation.Issue();

        Assert.Throws<InvalidOperationException>(() => quotation.ReviseDraft(lines, null));
        Assert.Equal(QuotationStatus.Issued, quotation.Status);
        Assert.Equal(250_000m, quotation.Lines[0].Total);
        Assert.Equal(230_000m, quotation.Price.Total);
    }

    [Fact]
    public void A_draft_cannot_be_accepted_or_converted()
    {
        var quotation = new Quotation([new(1, 250_000m)], null);
        Assert.Throws<InvalidOperationException>(quotation.Accept);
        Assert.Throws<InvalidOperationException>(() => Invoice.FromAcceptedQuotation(quotation));
    }

    [Theory]
    [InlineData(QuotationStatus.Declined)]
    [InlineData(QuotationStatus.Expired)]
    public void Closed_quotations_cannot_be_accepted_or_converted(QuotationStatus status)
    {
        var quotation = new Quotation([new(1, 250_000m)], null);
        quotation.Issue();

        if (status == QuotationStatus.Declined)
            quotation.Decline();
        else
            quotation.Expire();

        Assert.Equal(status, quotation.Status);
        Assert.Throws<InvalidOperationException>(quotation.Accept);
        Assert.Throws<InvalidOperationException>(() => Invoice.FromAcceptedQuotation(quotation));
    }

    [Fact]
    public void Invoice_adds_fees_without_rediscounting_the_accepted_price()
    {
        var quotation = new Quotation([new(1, 250_000m)], new DiscountRule(25_000m, 8m));
        quotation.Issue();
        quotation.Accept();
        var invoice = Invoice.FromAcceptedQuotation(quotation);

        invoice.AddFee(new InvoiceFee("Revision", 10_000m));

        Assert.Equal(QuotationStatus.Accepted, quotation.Status);
        Assert.Equal(230_000m, quotation.Price.Total);
        Assert.Equal(20_000m, invoice.ServicePrice.Discount);
        Assert.Equal(10_000m, invoice.FeeTotal);
        Assert.Equal(240_000m, invoice.Total);
        Assert.Equal("Revision", Assert.Single(invoice.Fees).Description);
    }

    [Fact]
    public void Direct_invoice_uses_its_selected_discount_and_validates_issuance()
    {
        var invoice = Invoice.CreateDirect([new(1, 100_000m)], new DiscountRule(50_000m, 10m));
        var date = new DateOnly(2026, 12, 15);

        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.Issue(date, date.AddDays(-1)));
        Assert.False(invoice.IsIssued);
        invoice.Issue(date, date);

        Assert.Equal(90_000m, invoice.Total);
        Assert.Equal(date, invoice.DueOn);
        Assert.Throws<InvalidOperationException>(() => invoice.AddFee(new InvoiceFee("Revision", 10_000m)));
        Assert.Throws<InvalidOperationException>(() => invoice.Issue(date, date));
    }

    [Fact]
    public void Fees_require_a_description_and_a_positive_rounded_amount()
    {
        Assert.Throws<ArgumentException>(() => new InvoiceFee(" ", 1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new InvoiceFee("Revision", -1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new InvoiceFee("Revision", 0.004m));
        Assert.Equal(0.01m, new InvoiceFee("Revision", 0.005m).Amount);
    }
}
