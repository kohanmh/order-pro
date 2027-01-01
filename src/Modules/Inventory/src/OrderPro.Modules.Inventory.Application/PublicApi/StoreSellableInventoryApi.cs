using OrderPro.BuildingBlocks.Application.Composition;


using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Application.PublicApi;

[ModulePublicApi(typeof(IStoreSellableInventoryApi))]
internal sealed class StoreSellableInventoryApi(ISellableInventoryQueryRepository repository) : IStoreSellableInventoryApi
{
    public async Task<Result<IReadOnlyList<SellableInventoryItemResult>>> GetSellableAsync(
        SellableInventoryRequest request,
        CancellationToken cancellationToken = default)
    {
        SellableInventoryItemRequest[] items =
        [
            .. request.Items
                .Where(item => item.ProductId != Guid.Empty && item.VendorBranchId != Guid.Empty)
                .GroupBy(item => (item.ProductId, item.VendorBranchId))
                .Select(group => group.First())
        ];

        if (items.Length == 0)
        {
            return Result.Success<IReadOnlyList<SellableInventoryItemResult>>([]);
        }


        var results = new List<SellableInventoryItemResult>(items.Length);

        foreach (SellableInventoryItemRequest[] batch in items.Chunk(SellableStockLimits.MaxBulkPairs))
        {
            results.AddRange(await repository.GetAsync(batch, cancellationToken));
        }

        return results;
    }

}