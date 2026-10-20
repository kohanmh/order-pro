using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Update;

internal sealed class UpdateModelCommandValidator : AbstractValidator<UpdateModelCommand>
{
    public UpdateModelCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Version).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}
