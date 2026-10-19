using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Complete;

internal sealed class CompleteVisitCommandValidator : AbstractValidator<CompleteVisitCommand>
{
    public CompleteVisitCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.VisitId).NotEmpty();
        RuleFor(x => x.Outcome).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Note).MaximumLength(300);
    }
}
