using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.DeleteVisit;

internal sealed class DeleteVisitCommandValidator : AbstractValidator<DeleteVisitCommand>
{
    public DeleteVisitCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
