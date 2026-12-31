using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Inventory.Application.Transfers.Commands.ReceiveStockTransfer;

internal sealed class ReceiveStockTransferCommandValidator : AbstractValidator<ReceiveStockTransferCommand>
{
    public ReceiveStockTransferCommandValidator()
    {
        RuleFor(x => x.TransferId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
