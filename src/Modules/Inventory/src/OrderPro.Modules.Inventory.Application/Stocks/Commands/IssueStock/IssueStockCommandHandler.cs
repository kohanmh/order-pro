using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.IssueStock;

internal sealed class IssueStockCommandHandler(
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
    IWarehouseCommandRepository warehouses,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<IssueStockCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        IssueStockCommand request,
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
            "issue",
            -Math.Abs(request.Quantity),
            cancellationToken);
}
