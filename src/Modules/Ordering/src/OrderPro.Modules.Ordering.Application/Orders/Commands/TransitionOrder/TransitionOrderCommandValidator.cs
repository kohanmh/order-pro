using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.TransitionOrder;

internal sealed class TransitionOrderCommandValidator : AbstractValidator<TransitionOrderCommand>
{
    public TransitionOrderCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Action).NotEmpty().MaximumLength(32);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
