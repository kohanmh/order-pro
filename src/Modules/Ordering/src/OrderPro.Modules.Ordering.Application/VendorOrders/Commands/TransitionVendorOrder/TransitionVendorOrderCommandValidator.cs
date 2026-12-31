using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Commands.TransitionVendorOrder;

internal sealed class TransitionVendorOrderCommandValidator : AbstractValidator<TransitionVendorOrderCommand>
{
    public TransitionVendorOrderCommandValidator()
    {
        RuleFor(x => x.VendorOrderId).NotEmpty();
        RuleFor(x => x.Action).NotEmpty().MaximumLength(40);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
