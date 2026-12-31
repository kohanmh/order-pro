using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.ProposeSubstitution;

internal sealed class ProposeSubstitutionCommandValidator : AbstractValidator<ProposeSubstitutionCommand>
{
    public ProposeSubstitutionCommandValidator()
    {
        RuleFor(x => x.OrderLineId).NotEmpty();
        RuleFor(x => x.SubstituteProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.UnitPriceMinorUnits).GreaterThanOrEqualTo(0);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
