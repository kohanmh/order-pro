using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.CreateTaxRate;

internal sealed class CreateTaxRateCommandValidator : AbstractValidator<CreateTaxRateCommand>
{
    public CreateTaxRateCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Percent).InclusiveBetween(0, 100);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
