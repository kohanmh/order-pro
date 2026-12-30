using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.IssueStock;

internal sealed class IssueStockCommandHandler(
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<IssueStockCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        IssueStockCommand request,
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
            "issue",
            -Math.Abs(request.Quantity),
            cancellationToken);
}
