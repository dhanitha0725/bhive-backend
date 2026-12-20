using bhive.domain.Pricing;

namespace bhive.application.Interfaces;

public interface IDiscountRuleWriter
{
    // Use the tenant ID established by the application authorization boundary.
    Task SaveAsync(Guid tenantId, DiscountRule rule, CancellationToken cancellationToken);
}
