using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

/// <summary>
/// Validates selected discount products against Catalog ownership (Product.VendorId).
/// Does not invent VendorIds from product owners — explicit scheme vendors stay as sent.
/// </summary>
internal static class DiscountProductOwnership
{
    public static async Task<Result> ValidateAsync(
        ICatalogProductDirectoryApi catalogApi,
        DiscountCategory category,
        IReadOnlyList<Guid> productIds,
        IReadOnlyList<Guid>? vendorIds,
        CancellationToken cancellationToken,
        IReadOnlyList<Guid>? giftProductIds = null)
    {
        Result<DiscountCatalogProducts> loaded = await DiscountCatalogLookup.LoadAsync(
            catalogApi,
            productIds,
            giftProductIds,
            [],
            cancellationToken);
        if (loaded.IsFailure)
        {
            return Result.Failure(loaded.Error);
        }

        return Validate(loaded.Value, category, vendorIds);
    }

    public static Result Validate(
        DiscountCatalogProducts catalogProducts,
        DiscountCategory category,
        IReadOnlyList<Guid>? vendorIds)
    {
        IReadOnlyList<Guid> vendors = vendorIds ?? [];
        Guid[] giftIds = [.. catalogProducts.GiftProductIds];
        Guid[] distinctProducts = [.. catalogProducts.AllProductIds];
        if (distinctProducts.Length == 0)
        {
            return Result.Success();
        }

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> byId = catalogProducts.Products;

        List<Guid> missing = [];
        List<(Guid ProductId, string Name)> withoutOwner = [];
        foreach (Guid productId in distinctProducts)
        {
            if (!byId.TryGetValue(productId, out CatalogProductLookupItem? item))
            {
                missing.Add(productId);
                continue;
            }

            if (item.VendorId is null || item.VendorId == Guid.Empty)
            {
                withoutOwner.Add((productId, item.Name));
            }
        }

        if (missing.Count > 0)
        {
            return Result.Failure(
                category == DiscountCategory.Volume
                    ? DiscountErrors.ProductMissingFromCatalog
                    : DiscountErrors.ProductNotFound(missing[0]));
        }

        bool requireOwner = category is DiscountCategory.Combo or DiscountCategory.Volume || vendors.Count > 0;
        if (withoutOwner.Count > 0 && requireOwner)
        {
            (Guid productId, string name) = withoutOwner[0];
            return Result.Failure(
                category == DiscountCategory.Volume
                    ? DiscountErrors.ProductVendorMissing
                    : DiscountErrors.ProductVendorUnknown(productId, name));
        }

        Guid[] explicitVendors = [.. vendors.Where(id => id != Guid.Empty).Distinct()];
        if (explicitVendors.Length > 0)
        {
            foreach (CatalogProductLookupItem item in byId.Values)
            {
                if (item.VendorId is Guid owner
                    && owner != Guid.Empty
                    && !explicitVendors.Contains(owner))
                {
                    return Result.Failure(
                        DiscountErrors.ProductVendorMismatch(item.Id, item.Name));
                }
            }
        }

        if (category is DiscountCategory.Combo or DiscountCategory.Volume)
        {
            Guid[] owners =
            [
                .. byId.Values
                    .Select(item => item.VendorId)
                    .Where(id => id is Guid vendor && vendor != Guid.Empty)
                    .Cast<Guid>()
                    .Distinct()
            ];
            if (owners.Length > 1)
            {
                CatalogProductLookupItem? mismatch = byId.Values
                    .FirstOrDefault(item => item.VendorId != owners[0]);
                if (category == DiscountCategory.Volume)
                {
                    bool giftMismatch = giftIds.Any(id =>
                        byId.TryGetValue(id, out CatalogProductLookupItem? gift)
                        && gift.VendorId is Guid giftVendor
                        && giftVendor != Guid.Empty
                        && giftVendor != owners[0]);
                    if (giftMismatch)
                    {
                        return Result.Failure(DiscountErrors.VolumeGiftVendorMismatch);
                    }

                    return Result.Failure(
                        DiscountErrors.VolumeProductsMustShareVendor(
                            mismatch?.Id ?? distinctProducts[0],
                            mismatch?.Name ?? string.Empty));
                }

                return Result.Failure(
                    DiscountErrors.ComboProductsMustShareVendor(
                        mismatch?.Id ?? distinctProducts[0],
                        mismatch?.Name ?? string.Empty));
            }
        }

        return Result.Success();
    }
}
