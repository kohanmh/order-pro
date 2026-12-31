using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.ArchiveTaxRate;

internal sealed class ArchiveTaxRateCommandValidator : AbstractValidator<ArchiveTaxRateCommand>
{
    public ArchiveTaxRateCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
