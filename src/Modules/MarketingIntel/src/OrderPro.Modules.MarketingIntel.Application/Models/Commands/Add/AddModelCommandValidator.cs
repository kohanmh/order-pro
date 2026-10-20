using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Add;

internal sealed class AddModelCommandValidator : AbstractValidator<AddModelCommand>
{
    public AddModelCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Version).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}
