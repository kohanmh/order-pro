using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Edit;

internal sealed class EditSegmentCommandValidator : AbstractValidator<EditSegmentCommand>
{
    public EditSegmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.RuleJson).MaximumLength(4000);
    }
}
