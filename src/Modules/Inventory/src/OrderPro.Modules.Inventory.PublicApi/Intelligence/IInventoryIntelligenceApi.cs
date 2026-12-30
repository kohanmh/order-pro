using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.PublicApi;

public interface IInventoryIntelligenceApi
{
    Task<Result<IReadOnlyList<InventoryIntelligenceStock>>> ListStocksAsync(Guid? productId, CancellationToken cancellationToken);
}

public sealed record InventoryIntelligenceStock(Guid Id, Guid ProductId, Guid WarehouseId, decimal Available);
