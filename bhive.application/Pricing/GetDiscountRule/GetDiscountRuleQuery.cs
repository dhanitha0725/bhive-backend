using bhive.application.DTOs.PricingDtos;
using bhive.application.DTOs.UserDtos;
using MediatR;

namespace bhive.application.Pricing.GetDiscountRule;

public sealed record GetDiscountRuleQuery(ExternalIdentityDto Identity, Guid TenantId)
    : IRequest<Result<DiscountRuleDto>>;
