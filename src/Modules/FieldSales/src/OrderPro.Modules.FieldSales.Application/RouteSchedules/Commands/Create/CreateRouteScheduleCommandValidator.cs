using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Commands.Create;

internal sealed class CreateRouteScheduleCommandValidator : AbstractValidator<CreateRouteScheduleCommand>
{
    public CreateRouteScheduleCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.VisitorId).NotEmpty();
    }
}
