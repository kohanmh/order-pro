namespace OrderPro.Modules.Ordering.Application.Carts.Commands.SetCartCoupons;

internal sealed class SetCartCouponsCommandValidator : AbstractValidator<SetCartCouponsCommand>
{
    public SetCartCouponsCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.CouponCodes).NotNull();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.BearerToken).NotEmpty();
    }
}
