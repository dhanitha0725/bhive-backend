using bhive.application.DTOs.PricingDtos;
using bhive.application.Interfaces;
using MediatR;

namespace bhive.application.Pricing.GetDiscountRule;

public sealed class GetDiscountRuleHandler(ITenantMembershipReader memberships, IDiscountRuleReader reader)
    : IRequestHandler<GetDiscountRuleQuery, Result<DiscountRuleDto>>
{
    public async Task<Result<DiscountRuleDto>> Handle(GetDiscountRuleQuery query, CancellationToken cancellationToken)
    {
        if (query.TenantId == Guid.Empty ||
            !await memberships.IsActiveOwnerAsync(query.Identity, query.TenantId, cancellationToken))
            return new Result<DiscountRuleDto>.Forbidden();

        var rule = await reader.GetAsync(query.TenantId, cancellationToken);
        return rule is null
            ? new Result<DiscountRuleDto>.NotFound()
            : new Result<DiscountRuleDto>.Success(new DiscountRuleDto(rule.Threshold, rule.Percentage));
    }
}
