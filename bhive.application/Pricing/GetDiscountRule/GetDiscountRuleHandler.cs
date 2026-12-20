using bhive.application.DTOs.PricingDtos;
using bhive.application.Interfaces;
using MediatR;

namespace bhive.application.Pricing.GetDiscountRule;

public sealed class GetDiscountRuleHandler(ITenantMembershipReader memberships, IDiscountRuleReader reader)
    : IRequestHandler<GetDiscountRuleQuery, GetDiscountRuleResult>
{
    public async Task<GetDiscountRuleResult> Handle(GetDiscountRuleQuery query, CancellationToken cancellationToken)
    {
        if (query.TenantId == Guid.Empty ||
            !await memberships.IsActiveOwnerAsync(query.Identity, query.TenantId, cancellationToken))
            return new(false, null);

        var rule = await reader.GetAsync(query.TenantId, cancellationToken);
        return new(true, rule is null ? null : new DiscountRuleDto(rule.Threshold, rule.Percentage));
    }
}
