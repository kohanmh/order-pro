using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetBulkAvailableStock;

public sealed record BulkAvailableStockItem(Guid ProductId, Guid WarehouseId);

public sealed record GetBulkAvailableStockQuery(IReadOnlyList<BulkAvailableStockItem> Items)
    : IQuery<IReadOnlyList<GetAvailableStock.AvailableStockResponse>>;
