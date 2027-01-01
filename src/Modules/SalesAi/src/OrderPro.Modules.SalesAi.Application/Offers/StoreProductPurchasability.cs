using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers;

public enum StorePurchaseStatus
{
    Purchasable = 1,
    NotPurchasable = 2,
    Unknown = 3,
    Unauthorized = 4
}

public sealed record StorePurchaseScope(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    Guid ProductId,
    int Quantity,
    bool VisitorSession);

public sealed record StorePurchaseCheck(StorePurchaseStatus Status, string PublicReason);

public sealed class StoreProductPurchasability(
    ICustomerStoreAccessApi customers,
    ICatalogQueryApi catalog,
    IPricingOfferApi pricing,
    IInventoryAvailabilityApi inventory,
    IDateTimeProvider clock)
{
    public async Task<StorePurchaseCheck> CheckAsync(StorePurchaseScope scope, CancellationToken cancellationToken)
    {
        if (scope.UserId == Guid.Empty
            || scope.CustomerId == Guid.Empty
            || scope.StoreId == Guid.Empty
            || scope.ProductId == Guid.Empty
            || scope.Quantity <= 0)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.Unknown, "purchase_scope_incomplete");
        }

        CustomerStorefrontAudienceLookup audience = await customers.GetStorefrontAudienceAsync(
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            cancellationToken);
        if (audience.Status == CustomerStorefrontAudienceStatus.Unavailable)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.Unknown, "store_access_unknown");
        }

        if (audience.Status != CustomerStorefrontAudienceStatus.Accessible)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.Unauthorized, "store_not_allowed");
        }

        Result<IReadOnlyList<CatalogProductLookupItem>> lookup =
            await catalog.LookupProductsResultAsync([scope.ProductId], cancellationToken);
        if (lookup.IsFailure)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.Unknown, "catalog_lookup_unknown");
        }

        CatalogProductLookupItem? product = lookup.Value.FirstOrDefault(item => item.Id == scope.ProductId);
        if (product is null)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.NotPurchasable, "product_missing");
        }

        if (!product.IsActive || product.VendorId is not Guid ownerVendorId || ownerVendorId == Guid.Empty)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.NotPurchasable, "product_not_purchasable");
        }

        if (!QuantityAllowed(product, scope.Quantity))
        {
            return new StorePurchaseCheck(StorePurchaseStatus.NotPurchasable, "quantity_not_orderable");
        }

        Result<CatalogProductDiscountFacts> facts = await catalog.GetProductDiscountFactsAsync(
            scope.ProductId,
            scope.CustomerId,
            scope.StoreId,
            scope.UserId,
            cancellationToken);
        if (facts.IsFailure)
        {
            return facts.Error.Code == "Products.CategoryNotPermitted"
                ? new StorePurchaseCheck(StorePurchaseStatus.Unauthorized, "category_not_permitted")
                : new StorePurchaseCheck(StorePurchaseStatus.Unknown, "category_scope_unknown");
        }

        Result<IReadOnlyList<CustomerOrderableBranch>> branches = await customers.GetOrderableBranchesAsync(
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            delegated: scope.VisitorSession,
            cancellationToken);
        if (branches.IsFailure)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.Unknown, "branch_scope_unknown");
        }

        CustomerOrderableBranch[] ownerBranches =
        [
            .. branches.Value.Where(branch =>
                branch.VendorId == ownerVendorId
                && branch.VendorBranchId != Guid.Empty)
        ];
        if (ownerBranches.Length != 1)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.NotPurchasable, "branch_not_unique");
        }

        Guid branchId = ownerBranches[0].VendorBranchId;
        Result<IReadOnlyList<PricingResolvedProductOffer>> offers = await pricing.ResolveProductOffersAsync(
            scope.CustomerId,
            scope.StoreId,
            [new PricingProductOfferLine(scope.ProductId, scope.Quantity)],
            accessToken: string.Empty,
            scope.UserId,
            scope.VisitorSession,
            cancellationToken);
        if (offers.IsFailure)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.Unknown, "offer_lookup_unknown");
        }

        PricingResolvedProductOffer? resolved = offers.Value.FirstOrDefault(item => item.ProductId == scope.ProductId);
        PricingVerifiedOffer? offer = resolved?.Offer;
        if (offer is null
            || offer.ProductId != scope.ProductId
            || offer.VendorId != ownerVendorId
            || offer.VendorBranchId != branchId
            || offer.VendorProductId == Guid.Empty
            || offer.SellPrice < 0
            || offer.ValidUntilUtc is DateTime until && until < clock.UtcNow)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.NotPurchasable, "supply_not_purchasable");
        }

        var key = new InventoryAvailabilityKey(scope.ProductId, branchId);
        InventoryAvailabilityLookup stock = await inventory.LookupAvailableQuantitiesAsync(
            scope.StoreId,
            [key],
            cancellationToken);
        Result<decimal> available = stock.QuantityOrFailure(key, SalesAiErrors.PurchasabilityUnknown);
        if (available.IsFailure)
        {
            return new StorePurchaseCheck(StorePurchaseStatus.Unknown, "store_stock_unknown");
        }

        return available.Value >= scope.Quantity
            ? new StorePurchaseCheck(StorePurchaseStatus.Purchasable, "purchasable")
            : new StorePurchaseCheck(StorePurchaseStatus.NotPurchasable, "insufficient_stock");
    }

    public static Error ToError(StorePurchaseCheck check) =>
        check.Status switch
        {
            StorePurchaseStatus.Unknown => SalesAiErrors.PurchasabilityUnknown,
            StorePurchaseStatus.Unauthorized => SalesAiErrors.ProductNotOrderable,
            _ => SalesAiErrors.ProductNotOrderable
        };

    private static bool QuantityAllowed(CatalogProductLookupItem product, int quantity)
    {
        int minimum = product.MinOrderQuantity <= 0 ? 1 : product.MinOrderQuantity;
        int pack = product.PackSize <= 0 ? 1 : product.PackSize;
        if (quantity < minimum || quantity % pack != 0)
        {
            return false;
        }

        return product.MaxOrderQuantity <= 0 || quantity <= product.MaxOrderQuantity;
    }
}