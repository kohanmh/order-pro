using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.TransitionShipment;

internal sealed class TransitionShipmentCommandValidator : AbstractValidator<TransitionShipmentCommand>
{
    public TransitionShipmentCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.ShipmentId).NotEmpty();
        RuleFor(x => x.Action).NotEmpty().MaximumLength(40);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
