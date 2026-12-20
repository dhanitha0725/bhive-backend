using bhive.application.Interfaces;
using bhive.domain.Pricing;
using FluentValidation;
using MediatR;

namespace bhive.application.Pricing.UpdateDiscountRule;

public sealed class UpdateDiscountRuleHandler(
    ITenantMembershipReader memberships,
    IValidator<UpdateDiscountRuleCommand> validator,
    IDiscountRuleWriter writer) : IRequestHandler<UpdateDiscountRuleCommand, UpdateDiscountRuleResult>
{
    public async Task<UpdateDiscountRuleResult> Handle(UpdateDiscountRuleCommand command, CancellationToken cancellationToken)
    {
        if (command.TenantId == Guid.Empty ||
            !await memberships.IsActiveOwnerAsync(command.Identity, command.TenantId, cancellationToken))
            return new(false);

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
            return new(true, validation.ToDictionary());

        var rule = new DiscountRule(command.Rule.Threshold!.Value, command.Rule.Percentage!.Value);
        await writer.SaveAsync(command.TenantId, rule, cancellationToken);
        return new(true);
    }
}
