using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.DecrementCartItem;

internal sealed class DecrementCartItemCommandValidator : AbstractValidator<DecrementCartItemCommand>
{
    public DecrementCartItemCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
