using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.PrepareReturnItems;

internal sealed class PrepareReturnItemsCommandValidator : AbstractValidator<PrepareReturnItemsCommand>
{
    public PrepareReturnItemsCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.ReturnId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Items).NotEmpty().Must(x => x.Count <= 500);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.OrderLineId).NotEmpty();
            item.RuleFor(x => x.Quantity).GreaterThan(0);
            item.RuleFor(x => x.Condition).NotEmpty();
            item.RuleFor(x => x.Resolution).NotEmpty();
        });
    }
}
