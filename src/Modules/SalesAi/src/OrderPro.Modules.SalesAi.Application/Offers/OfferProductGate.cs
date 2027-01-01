using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers;

internal static class OfferProductGate
{
    public static async Task<Result> EnsureAsync(
        ICatalogQueryApi catalog,
        StoreProductPurchasability purchasability,
        Guid? productId,
        Guid customerId,
        Guid? storeId,
        Guid? userId,
        int quantity,
        bool visitorSession,
        CancellationToken cancellationToken)
    {
        if (productId is not Guid id || id == Guid.Empty)
        {
            return Result.Success();
        }

        if (storeId is not Guid store || store == Guid.Empty)
        {
            Result<IReadOnlyList<CatalogProductLookupItem>> lookup =
                await catalog.LookupProductsResultAsync([id], cancellationToken);
            if (lookup.IsFailure)
            {
                return Result.Failure(SalesAiErrors.ProductLookupUnknown);
            }

            return lookup.Value.Any(item => item.Id == id)
                ? Result.Success()
                : Result.Failure(SalesAiErrors.ProductNotInCatalog);
        }

        StorePurchaseCheck check = await purchasability.CheckAsync(
            new StorePurchaseScope(
                userId ?? Guid.Empty,
                customerId,
                store,
                id,
                quantity <= 0 ? 1 : quantity,
                visitorSession),
            cancellationToken);
        return check.Status == StorePurchaseStatus.Purchasable
            ? Result.Success()
            : Result.Failure(StoreProductPurchasability.ToError(check));
    }
}