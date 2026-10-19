using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Override;

internal sealed class OverrideVisitCommandValidator : AbstractValidator<OverrideVisitCommand>
{
    public OverrideVisitCommandValidator()
    {
        RuleFor(x => x.VisitId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(300);
    }
}
