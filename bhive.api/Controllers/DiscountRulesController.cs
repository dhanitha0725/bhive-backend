using bhive.api.Authentication;
using bhive.application.DTOs.PricingDtos;
using bhive.application.Pricing.GetDiscountRule;
using bhive.application.Pricing.UpdateDiscountRule;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace bhive.api.Controllers;

[ApiController]
[Authorize(Policy = AuthenticationRegistration.OwnerApi)]
[Route("tenants/{tenantId:guid}/discount-rule")]
public sealed class DiscountRulesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid tenantId, CancellationToken cancellationToken)
    {
        if (User.GetExternalIdentity() is not { } identity)
            return Forbid();

        var result = await sender.Send(new GetDiscountRuleQuery(identity, tenantId), cancellationToken);
        if (!result.IsOwner)
            return Forbid();

        return result.Rule is null ? NotFound() : Ok(result.Rule);
    }

    [HttpPut]
    public async Task<IActionResult> Put(Guid tenantId, UpdateDiscountRuleDto request, CancellationToken cancellationToken)
    {
        if (User.GetExternalIdentity() is not { } identity)
            return Forbid();

        var result = await sender.Send(new UpdateDiscountRuleCommand(identity, tenantId, request), cancellationToken);
        if (!result.IsOwner)
            return Forbid();

        if (result.Errors is { } errors)
            return ValidationProblem(new ValidationProblemDetails(errors));

        return NoContent();
    }
}
