using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;

public sealed record GetAvailableStockQuery(Guid ProductId, Guid WarehouseId) : IQuery<AvailableStockResponse>;
