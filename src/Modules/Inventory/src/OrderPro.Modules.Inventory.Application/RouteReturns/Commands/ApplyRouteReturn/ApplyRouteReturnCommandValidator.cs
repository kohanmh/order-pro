using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Inventory.Application.RouteReturns.Commands.ApplyRouteReturn;

internal sealed class ApplyRouteReturnCommandValidator : AbstractValidator<ApplyRouteReturnCommand>
{
    public ApplyRouteReturnCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.ShipmentItemId).NotEmpty();
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.LotNumberSnapshot).NotEmpty().MaximumLength(100);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey(140);
        RuleFor(x => x.SellableQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DamagedQuantity).GreaterThanOrEqualTo(0);
    }
}
