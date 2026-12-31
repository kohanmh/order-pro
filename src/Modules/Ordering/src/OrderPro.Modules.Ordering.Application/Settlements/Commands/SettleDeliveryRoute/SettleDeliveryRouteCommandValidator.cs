using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Settlements.Commands.SettleDeliveryRoute;

internal sealed class SettleDeliveryRouteCommandValidator : AbstractValidator<SettleDeliveryRouteCommand>
{
    public SettleDeliveryRouteCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Outcomes).NotNull();
    }
}
