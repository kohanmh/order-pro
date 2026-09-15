using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;

internal sealed class ReserveDiscountsCommandValidator : AbstractValidator<ReserveDiscountsCommand>
{
    public ReserveDiscountsCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Quote).NotNull();
    }
}
