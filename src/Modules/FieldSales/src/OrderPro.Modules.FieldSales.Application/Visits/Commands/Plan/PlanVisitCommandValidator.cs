using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Plan;

internal sealed class PlanVisitCommandValidator : AbstractValidator<PlanVisitCommand>
{
    public PlanVisitCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.ClientOperationId).ValidIdempotencyKey();
    }
}
