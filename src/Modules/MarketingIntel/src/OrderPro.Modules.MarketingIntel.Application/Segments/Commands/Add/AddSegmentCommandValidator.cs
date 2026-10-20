using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Add;

internal sealed class AddSegmentCommandValidator : AbstractValidator<AddSegmentCommand>
{
    public AddSegmentCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.RuleJson).MaximumLength(4000);
    }
}
