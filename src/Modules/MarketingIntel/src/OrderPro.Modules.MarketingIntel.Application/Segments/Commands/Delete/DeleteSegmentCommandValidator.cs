using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Delete;

internal sealed class DeleteSegmentCommandValidator : AbstractValidator<DeleteSegmentCommand>
{
    public DeleteSegmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
