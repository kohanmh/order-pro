using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.RemoveRouteStop;

internal sealed class RemoveRouteStopCommandValidator : AbstractValidator<RemoveRouteStopCommand>
{
    public RemoveRouteStopCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.StopId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
