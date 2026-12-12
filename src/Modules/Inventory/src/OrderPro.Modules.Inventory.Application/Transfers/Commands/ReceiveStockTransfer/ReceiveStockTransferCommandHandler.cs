namespace OrderPro.Modules.Inventory.Application.Transfers.Commands.ReceiveStockTransfer;

internal sealed class ReceiveStockTransferCommandHandler(StockTransferWorkflow workflow)
    : ICommandHandler<ReceiveStockTransferCommand, StockTransferResponse>
{
    public Task<Result<StockTransferResponse>> Handle(
        ReceiveStockTransferCommand request,
        CancellationToken cancellationToken) =>
        workflow.TransitionAsync(
            request.TransferId,
            request.RowVersion,
            request.IdempotencyKey,
            false,
            cancellationToken);
}
