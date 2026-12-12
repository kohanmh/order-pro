namespace OrderPro.Modules.Inventory.Application.Maintenance.Commands.QuarantineExpiredLots;

internal sealed class QuarantineExpiredLotsCommandValidator
    : AbstractValidator<QuarantineExpiredLotsCommand>
{
    public QuarantineExpiredLotsCommandValidator()
    {
        RuleFor(x => x.Limit).GreaterThan(0).When(x => x.Limit.HasValue);
    }
}
