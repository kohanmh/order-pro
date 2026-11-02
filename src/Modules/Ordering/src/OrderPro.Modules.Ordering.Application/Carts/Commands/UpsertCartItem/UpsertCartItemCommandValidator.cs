using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.UpsertCartItem;

internal sealed class UpsertCartItemCommandValidator : AbstractValidator<UpsertCartItemCommand>
{
    public UpsertCartItemCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.BearerToken).NotEmpty();
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.VendorProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.MutationSource).MaximumLength(64);
    }
}
