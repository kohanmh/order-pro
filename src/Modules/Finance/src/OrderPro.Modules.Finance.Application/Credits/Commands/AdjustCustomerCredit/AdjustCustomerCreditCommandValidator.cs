using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Credits.Commands.AdjustCustomerCredit;

internal sealed class AdjustCustomerCreditCommandValidator : AbstractValidator<AdjustCustomerCreditCommand>
{
    public AdjustCustomerCreditCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.TargetCommittedMinorUnits).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
