using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.PostPurchaseReceipt;

internal sealed class PostPurchaseReceiptCommandValidator : AbstractValidator<PostPurchaseReceiptCommand>
{
    public PostPurchaseReceiptCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.ReceiptId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
