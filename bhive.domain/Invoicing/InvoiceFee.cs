namespace bhive.domain.Invoicing;

public sealed record InvoiceFee
{
    public string Description { get; }
    public decimal Amount { get; }

    public InvoiceFee(string description, decimal amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        var roundedAmount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(roundedAmount, nameof(amount));

        Description = description.Trim();
        Amount = roundedAmount;
    }
}
