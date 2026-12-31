using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.CreatePurchaseReceipt;

internal sealed class CreatePurchaseReceiptCommandValidator : AbstractValidator<CreatePurchaseReceiptCommand>
{
    public CreatePurchaseReceiptCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.ReceiptNumber).NotEmpty().MaximumLength(60);
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.VendorBranchId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
