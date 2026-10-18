using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.SubmitAssistedOrder;

internal sealed class SubmitAssistedOrderCommandValidator : AbstractValidator<SubmitAssistedOrderCommand>
{
    public SubmitAssistedOrderCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.VisitId).NotEmpty();
        RuleFor(x => x.ClientOperationId).NotEmpty().MaximumLength(160);
    }
}
