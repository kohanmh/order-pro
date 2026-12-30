using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.ArchiveStock;

internal sealed class ArchiveStockCommandHandler(
    IStockCommandRepository stockRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveStockCommand>
{
    public async Task<Result> Handle(ArchiveStockCommand request, CancellationToken cancellationToken)
    {
        Stock? stock = await stockRepository.GetByIdAsync(request.StockId, cancellationToken);
        if (stock is null)
        {
            return Result.Failure(StockErrors.NotFound(request.StockId));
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
