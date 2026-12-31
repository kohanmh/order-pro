using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.ChangeDeliverySlotCapacity;

internal sealed class ChangeDeliverySlotCapacityCommandValidator
    : AbstractValidator<ChangeDeliverySlotCapacityCommand>
{
    public ChangeDeliverySlotCapacityCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.CapacityOrders).GreaterThan(0);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
