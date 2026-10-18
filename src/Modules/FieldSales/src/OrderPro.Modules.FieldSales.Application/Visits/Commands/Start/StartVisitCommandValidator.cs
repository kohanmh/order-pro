using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Start;

internal sealed class StartVisitCommandValidator : AbstractValidator<StartVisitCommand>
{
    public StartVisitCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.VisitId).NotEmpty();
    }
}
