using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.ArchiveBrand;

internal sealed class ArchiveBrandCommandValidator : AbstractValidator<ArchiveBrandCommand>
{
    public ArchiveBrandCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
