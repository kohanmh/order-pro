using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Commands.CreateVendorOrder;

internal sealed class CreateVendorOrderCommandValidator : AbstractValidator<CreateVendorOrderCommand>
{
    public CreateVendorOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.VendorBranchId).NotEmpty();
        RuleFor(x => x.PaymentMethodId).NotEmpty();
        RuleFor(x => x.DeliveryMethodId).NotEmpty();
        RuleFor(x => x.SubtotalMinorUnits).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
