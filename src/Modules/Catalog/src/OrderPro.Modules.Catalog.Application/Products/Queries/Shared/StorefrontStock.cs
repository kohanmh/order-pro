using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class StorefrontStock
{
    public static HashSet<Guid> AmbiguousProductIds(StoreProductScope scope) =>
        [.. scope.Offers.GroupBy(offer => offer.ProductId)
            .Where(group => group.Select(offer => offer.VendorBranchId).Distinct().Skip(1).Any())
            .Select(group => group.Key)];

    public static async Task<bool> ForSelectedOfferAsync(
        IInventoryApi inventory,
        Guid storeId,
        ProductCardResponse card,
        IReadOnlyDictionary<Guid, bool> stockByProduct,
        IReadOnlySet<Guid> ambiguousProductIds,
        CancellationToken cancellationToken)
    {
        if (!ambiguousProductIds.Contains(card.Id))
        {
            return stockByProduct.GetValueOrDefault(card.Id);
        }

        if (card.ListedVendorBranchId is not Guid selectedBranch)
        {
            return false;
        }

        Result<decimal> available = await inventory.GetAvailableQuantityAsync(
            card.Id, storeId, selectedBranch, cancellationToken);
        return available.IsSuccess && available.Value > 0;
    }
}
