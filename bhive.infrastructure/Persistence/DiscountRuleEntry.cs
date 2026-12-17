namespace bhive.infrastructure.Persistence;

internal sealed class DiscountRuleEntry
{
    public Guid TenantId { get; init; }
    public decimal Threshold { get; set; }
    public decimal Percentage { get; set; }
}
