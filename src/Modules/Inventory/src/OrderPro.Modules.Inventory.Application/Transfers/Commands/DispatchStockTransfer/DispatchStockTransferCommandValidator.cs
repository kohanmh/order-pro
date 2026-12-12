namespace OrderPro.Modules.Inventory.Application.Transfers.Commands.DispatchStockTransfer;

internal sealed class DispatchStockTransferCommandValidator : AbstractValidator<DispatchStockTransferCommand>
{
    public DispatchStockTransferCommandValidator()
    {
        RuleFor(x => x.TransferId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
