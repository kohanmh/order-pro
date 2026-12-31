using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CreateDeliverySlot;

internal sealed class CreateDeliverySlotCommandValidator : AbstractValidator<CreateDeliverySlotCommand>
{
    public CreateDeliverySlotCommandValidator()
    {
        RuleFor(x => x.VendorBranchId).NotEmpty();
        RuleFor(x => x.CapacityOrders).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
