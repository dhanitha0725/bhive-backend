using FluentValidation;

namespace bhive.application.Pricing.UpdateDiscountRule;

public sealed class UpdateDiscountRuleValidator : AbstractValidator<UpdateDiscountRuleCommand>
{
    public UpdateDiscountRuleValidator()
    {
        RuleFor(command => command.Rule.Threshold)
            .NotNull()
            .InclusiveBetween(0m, 9_999_999_999_999_999.99m)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
            .OverridePropertyName("Threshold");

        RuleFor(command => command.Rule.Percentage)
            .NotNull()
            .InclusiveBetween(0m, 100m)
            .PrecisionScale(7, 4, ignoreTrailingZeros: true)
            .OverridePropertyName("Percentage");
    }
}
