using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries;

internal interface ISellableInventoryQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<SellableInventoryItemResult>> GetAsync(IReadOnlyList<SellableInventoryItemRequest> items, CancellationToken cancellationToken);
}