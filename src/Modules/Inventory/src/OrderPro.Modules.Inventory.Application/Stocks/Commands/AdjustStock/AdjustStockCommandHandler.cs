using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.AdjustStock;

internal sealed class AdjustStockCommandHandler(
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
    IWarehouseCommandRepository warehouses,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<AdjustStockCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        AdjustStockCommand request,
        CancellationToken cancellationToken) =>
        StockLedger.ChangeAsync(
            stocks,
            movements,
            warehouses,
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
