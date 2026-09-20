using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Schedules;

internal sealed class CreateRouteScheduleCommandValidator : AbstractValidator<CreateRouteScheduleCommand>
{
    public CreateRouteScheduleCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.VisitorId).NotEmpty();
    }
}
