using OrderPro.BuildingBlocks.Application.Validation;
namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

internal sealed class CheckoutCartCommandValidator : AbstractValidator<CheckoutCartCommand>
{
    public CheckoutCartCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.OrderUserId).NotEmpty();
        RuleFor(x => x.BearerToken).NotEmpty();
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.PaymentMethodId).NotEmpty();
        RuleFor(x => x.DeliveryMethodId).NotEmpty();
        RuleFor(x => x.CartRowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Notes)
            .MaximumLength(4000)
            .When(x => !string.IsNullOrWhiteSpace(x.Notes));
    }
}
