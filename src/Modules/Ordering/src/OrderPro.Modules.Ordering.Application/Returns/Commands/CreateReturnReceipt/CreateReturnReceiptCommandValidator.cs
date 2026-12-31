using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.CreateReturnReceipt;

internal sealed class CreateReturnReceiptCommandValidator : AbstractValidator<CreateReturnReceiptCommand>
{
    public CreateReturnReceiptCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.ReturnId).NotEmpty();
        RuleFor(x => x.ReceiptNumber).NotEmpty().MaximumLength(60);
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Lines).NotEmpty().Must(x => x.Count <= 500);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.ReturnItemId).NotEmpty();
            line.RuleFor(x => x.Quantity).GreaterThan(0);
            line.RuleFor(x => x.InspectedCondition).NotEmpty();
            line.RuleFor(x => x.OriginalLotId).NotEmpty();
            line.RuleFor(x => x.ReceivedLotId).NotEmpty();
        });
    }
}
