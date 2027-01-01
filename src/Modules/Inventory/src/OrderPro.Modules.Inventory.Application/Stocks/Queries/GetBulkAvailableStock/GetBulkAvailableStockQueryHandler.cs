using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetBulkAvailableStock;

internal sealed class GetBulkAvailableStockQueryHandler(IStocksQueryRepository repository)
    : IQueryHandler<GetBulkAvailableStockQuery, IReadOnlyList<AvailableStockResponse>>
{
    public async Task<Result<IReadOnlyList<AvailableStockResponse>>> Handle(
        GetBulkAvailableStockQuery request, CancellationToken cancellationToken)
    {
        if (request.Items.Count == 0 || request.Items.Count > SellableStockLimits.MaxBulkPairs)
        {
            return Result.Failure<IReadOnlyList<AvailableStockResponse>>(StockErrors.InvalidOperation);
        }
        if (request.Items.Any(item => item.ProductId == Guid.Empty || item.WarehouseId == Guid.Empty))
        {
            return Result.Failure<IReadOnlyList<AvailableStockResponse>>(StockErrors.IdentifiersRequired);
        }
        return Result.Success(await repository.GetBulkAvailableStockAsync(request.Items, cancellationToken));
    }
}