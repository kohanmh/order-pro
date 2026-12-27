using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

/// <summary>
/// Per-request Catalog snapshot used by discount ownership and carton packaging checks.
/// </summary>
internal sealed class DiscountCatalogProducts
{
    public DiscountCatalogProducts(
        IReadOnlyList<Guid> eligibleProductIds,
        IReadOnlyList<Guid> giftProductIds,
        IReadOnlyList<Guid> cartonTierProductIds,
        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products)
    {
        EligibleProductIds = eligibleProductIds;
        GiftProductIds = giftProductIds;
        CartonTierProductIds = cartonTierProductIds;
        Products = products;
        AllProductIds =
        [
            .. eligibleProductIds
                .Concat(giftProductIds)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
    }

    public IReadOnlyList<Guid> EligibleProductIds { get; }

    public IReadOnlyList<Guid> GiftProductIds { get; }

    public IReadOnlyList<Guid> CartonTierProductIds { get; }

    public IReadOnlyList<Guid> AllProductIds { get; }

    public IReadOnlyDictionary<Guid, CatalogProductLookupItem> Products { get; }
}
