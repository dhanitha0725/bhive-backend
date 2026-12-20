using bhive.application.DTOs.PricingDtos;
using bhive.application.DTOs.UserDtos;
using MediatR;

namespace bhive.application.Pricing.UpdateDiscountRule;

public sealed record UpdateDiscountRuleCommand(ExternalIdentityDto Identity, Guid TenantId, UpdateDiscountRuleDto Rule)
    : IRequest<UpdateDiscountRuleResult>;

public sealed record UpdateDiscountRuleResult(bool IsOwner, IDictionary<string, string[]>? Errors = null);
