using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.DeleteHomepageSection;

internal sealed class DeleteHomepageSectionCommandValidator : AbstractValidator<DeleteHomepageSectionCommand>
{
    public DeleteHomepageSectionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
