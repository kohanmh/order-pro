using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.AddRouteStops;

internal sealed class AddRouteStopsCommandValidator : AbstractValidator<AddRouteStopsCommand>
{
    public AddRouteStopsCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Sequence).GreaterThan(0);
    }
}
