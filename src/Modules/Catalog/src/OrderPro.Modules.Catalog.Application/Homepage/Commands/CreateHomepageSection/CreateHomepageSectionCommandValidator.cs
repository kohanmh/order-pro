using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.CreateHomepageSection;

internal sealed class CreateHomepageSectionCommandValidator : AbstractValidator<CreateHomepageSectionCommand>
{
    public CreateHomepageSectionCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DisplayType).NotEmpty().MaximumLength(30);
        RuleFor(x => x.MaxProducts).GreaterThanOrEqualTo(1);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
