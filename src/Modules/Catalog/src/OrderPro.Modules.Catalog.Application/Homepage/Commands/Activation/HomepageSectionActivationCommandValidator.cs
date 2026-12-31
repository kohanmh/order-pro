using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.Activation;

internal sealed class HomepageSectionActivationCommandValidator
    : AbstractValidator<HomepageSectionActivationCommand>
{
    public HomepageSectionActivationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
