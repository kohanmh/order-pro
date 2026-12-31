using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Credits.Commands.OpenCreditAccount;

internal sealed class OpenCreditAccountCommandValidator : AbstractValidator<OpenCreditAccountCommand>
{
    public OpenCreditAccountCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.LimitMinorUnits).GreaterThanOrEqualTo(0);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
