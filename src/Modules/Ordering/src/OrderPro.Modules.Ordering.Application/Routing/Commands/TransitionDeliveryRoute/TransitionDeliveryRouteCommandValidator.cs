using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.TransitionDeliveryRoute;

internal sealed class TransitionDeliveryRouteCommandValidator : AbstractValidator<TransitionDeliveryRouteCommand>
{
    public TransitionDeliveryRouteCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Action).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
