using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.AddRouteStops;

internal sealed class AddRouteStopsCommandValidator : AbstractValidator<AddRouteStopsCommand>
{
    public AddRouteStopsCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.Stops).NotEmpty();
        RuleForEach(x => x.Stops).ChildRules(stop =>
        {
            stop.RuleFor(x => x.OrderId).NotEmpty();
            stop.RuleFor(x => x.Sequence)
                .GreaterThan(0)
                .When(x => x.Sequence is not null);
        });
    }
}
