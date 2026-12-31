using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.UpdateHomepageSection;

internal sealed class UpdateHomepageSectionCommandValidator : AbstractValidator<UpdateHomepageSectionCommand>
{
    public UpdateHomepageSectionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DisplayType).NotEmpty().MaximumLength(30);
        RuleFor(x => x.MaxProducts).GreaterThanOrEqualTo(1);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
