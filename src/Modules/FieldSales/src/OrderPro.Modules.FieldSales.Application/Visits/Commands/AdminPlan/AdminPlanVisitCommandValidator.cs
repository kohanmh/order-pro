using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.AdminPlan;

internal sealed class AdminPlanVisitCommandValidator : AbstractValidator<AdminPlanVisitCommand>
{
    public AdminPlanVisitCommandValidator()
    {
        RuleFor(x => x.VisitorId).NotEmpty();
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
    }
}
