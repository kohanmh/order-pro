using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Add;

internal sealed class AddSegmentCommandValidator : AbstractValidator<AddSegmentCommand>
{
    public AddSegmentCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.RuleJson).MaximumLength(4000);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Version).GreaterThan(0).When(x => x.Version is not null);
    }
}
