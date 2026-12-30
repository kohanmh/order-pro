using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;

internal sealed class GetAvailableStockQueryHandler(IStocksQueryRepository repository)
    : IQueryHandler<GetAvailableStockQuery, AvailableStockResponse>
{
    public async Task<Result<AvailableStockResponse>> Handle(
        GetAvailableStockQuery request,
        CancellationToken cancellationToken)
    {

        var parameters = new
        {
            request.ProductId,
            request.WarehouseId
        };
        AvailableStockResponse? row = await repository.GetAvailableStockAsync(parameters.ProductId, parameters.WarehouseId, cancellationToken);

        if (row is null)
        {
            return Result.Failure<AvailableStockResponse>(StockErrors.StockNotFound);
        }
        return row;
    }
}
