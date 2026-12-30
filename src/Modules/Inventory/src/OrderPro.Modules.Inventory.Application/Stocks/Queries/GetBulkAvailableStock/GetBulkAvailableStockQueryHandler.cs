using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetBulkAvailableStock;

internal sealed class GetBulkAvailableStockQueryHandler(IStocksQueryRepository repository)
    : IQueryHandler<GetBulkAvailableStockQuery, IReadOnlyList<AvailableStockResponse>>
{
    public async Task<Result<IReadOnlyList<AvailableStockResponse>>> Handle(
        GetBulkAvailableStockQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Items.Count is 0 or > 200)
        {
            return Result.Failure<IReadOnlyList<AvailableStockResponse>>(StockErrors.InvalidOperation);
        }

        var output = new List<AvailableStockResponse>();

        foreach (BulkAvailableStockItem item in request.Items)
        {
            AvailableStockResponse? row = await repository.GetBulkAvailableStockAsync(item.ProductId, item.WarehouseId, cancellationToken);

            if (row is not null)
            {
                output.Add(row);
            }
        }

        return output;
    }
}
