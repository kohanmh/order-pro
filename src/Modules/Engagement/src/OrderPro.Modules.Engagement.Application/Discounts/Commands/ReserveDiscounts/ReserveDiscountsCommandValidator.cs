using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;

internal sealed class ReserveDiscountsCommandValidator : AbstractValidator<ReserveDiscountsCommand>
{
    public ReserveDiscountsCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Quote).NotNull();
    }
}
