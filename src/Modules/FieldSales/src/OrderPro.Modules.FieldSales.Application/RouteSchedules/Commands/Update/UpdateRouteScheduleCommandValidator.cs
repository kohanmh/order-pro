using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Commands.Update;

internal sealed class UpdateRouteScheduleCommandValidator : AbstractValidator<UpdateRouteScheduleCommand>
{
    public UpdateRouteScheduleCommandValidator()
    {
        RuleFor(x => x.ScheduleId).NotEmpty();
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.VisitorId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
