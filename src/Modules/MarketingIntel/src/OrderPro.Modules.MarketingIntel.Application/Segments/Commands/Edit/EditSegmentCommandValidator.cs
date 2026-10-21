using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Edit;

internal sealed class EditSegmentCommandValidator : AbstractValidator<EditSegmentCommand>
{
    public EditSegmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.RuleJson).MaximumLength(4000);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Version).GreaterThan(0).When(x => x.Version is not null);
    }
}
