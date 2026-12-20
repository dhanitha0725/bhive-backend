using bhive.domain.Pricing;

namespace bhive.application.Interfaces;

public interface IDiscountRuleReader
{
    // Use the tenant ID established by the application authorization boundary.
    Task<DiscountRule?> GetAsync(Guid tenantId, CancellationToken cancellationToken);
}
