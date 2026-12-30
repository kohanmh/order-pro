using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.ArchiveStock;

internal sealed class ArchiveStockCommandHandler(
    IStockRepository stockRepository,
    IWarehouseRepository warehouses,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveStockCommand>
{
    public async Task<Result> Handle(ArchiveStockCommand request, CancellationToken cancellationToken)
    {
        Stock? stock = await stockRepository.GetAsync(request.StockId, cancellationToken);
        if (stock is null)
        {
            return Result.Failure(StockErrors.NotFound(request.StockId));
        }

        Warehouse? warehouse = await warehouses.GetAsync(stock.WarehouseId, cancellationToken);
        if (warehouse?.IsDistributorManaged == true)
        {
            return Result.Failure(StockErrors.DistributorManagedStock);
        }

        Result archive = stock.Archive();
        if (archive.IsFailure)
        {
            return archive;
        }

        return await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);
    }
}
