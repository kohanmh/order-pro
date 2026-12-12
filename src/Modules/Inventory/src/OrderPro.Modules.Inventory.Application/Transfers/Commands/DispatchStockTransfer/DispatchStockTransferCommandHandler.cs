namespace OrderPro.Modules.Inventory.Application.Transfers.Commands.DispatchStockTransfer;

internal sealed class DispatchStockTransferCommandHandler(StockTransferWorkflow workflow)
    : ICommandHandler<DispatchStockTransferCommand, StockTransferResponse>
{
    public Task<Result<StockTransferResponse>> Handle(
        DispatchStockTransferCommand request,
        CancellationToken cancellationToken) =>
        workflow.TransitionAsync(
            request.TransferId,
            request.RowVersion,
            request.IdempotencyKey,
            true,
            cancellationToken);
}
