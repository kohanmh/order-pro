using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.AdjustStock;

internal sealed class AdjustStockCommandHandler(
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<AdjustStockCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        AdjustStockCommand request,
        CancellationToken cancellationToken) =>
        StockLedger.ChangeAsync(
            stocks,
            movements,
            unitOfWork,
            clock,
            request.ProductId,
            request.WarehouseId,
            request.Quantity,
            request.IdempotencyKey,
            request.CorrelationId,
            request.RowVersion,
            "adjustment",
            request.Quantity,
            cancellationToken);
}
