using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.CheckIn;

internal sealed class CheckInVisitCommandValidator : AbstractValidator<CheckInVisitCommand>
{
    public CheckInVisitCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.VisitId).NotEmpty();
    }
}
