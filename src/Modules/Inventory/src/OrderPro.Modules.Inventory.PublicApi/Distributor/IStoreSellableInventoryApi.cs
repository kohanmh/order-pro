using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.PublicApi;

public interface IStoreSellableInventoryApi
{
    Task<Result<IReadOnlyList<SellableInventoryItemResult>>> GetSellableAsync(
        SellableInventoryRequest request,
        CancellationToken cancellationToken = default);
}
