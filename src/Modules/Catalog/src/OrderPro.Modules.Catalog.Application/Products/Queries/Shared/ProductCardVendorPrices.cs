using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class ProductCardVendorPrices
{
    public static async Task<IReadOnlyList<ProductCardResponse>> ApplyAsync(
        IPricingApi pricingApi,
        IReadOnlyList<ProductCardResponse> cards,
        Guid? vendorId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        if (cards.Count == 0)
        {
            return cards;
        }

        IReadOnlyList<PricingVendorListPrice> prices = await pricingApi.GetVendorListPricesAsync(
            cards.Select(card => new PricingVendorListPriceItem(
                card.Id,
                Math.Max(1, card.FirstValidOrderQuantity))).ToArray(),
            vendorId,
            customerId == Guid.Empty ? null : customerId,
            storeId == Guid.Empty ? null : storeId,
            cancellationToken);

        return ApplyListed(cards, prices);
    }

    public static async Task<IReadOnlyList<ProductCardResponse>> ApplyAsync(
        IVendorListPriceClient vendorListPrices,
        IReadOnlyList<ProductCardResponse> cards,
        Guid? vendorId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        if (cards.Count == 0)
        {
            return cards;
        }

        Result<IReadOnlyList<CatalogVendorListPrice>> prices = await vendorListPrices.GetAsync(
            cards.Select(card => new CatalogVendorListPriceItem(
                card.Id,
                Math.Max(1, card.FirstValidOrderQuantity))).ToArray(),
            vendorId,
            customerId == Guid.Empty ? null : customerId,
            storeId == Guid.Empty ? null : storeId,
            cancellationToken);
        if (prices.IsFailure || prices.Value.Count == 0)
        {
            return cards;
        }

        return ApplyListed(
            cards,
            prices.Value.Select(item => new PricingVendorListPrice(item.ProductId, item.Price, item.VendorId)));
    }

    private static IReadOnlyList<ProductCardResponse> ApplyListed(
        IReadOnlyList<ProductCardResponse> cards,
        IEnumerable<PricingVendorListPrice> prices)
    {
        var byProduct = prices
            .GroupBy(item => item.ProductId)
            .ToDictionary(group => group.Key, group => group.First());
        if (byProduct.Count == 0)
        {
            return cards;
        }

        return cards.Select(card =>
        {
            if (!byProduct.TryGetValue(card.Id, out PricingVendorListPrice? listed))
            {
                return card;
            }

            Guid? listedVendor = listed.VendorId == Guid.Empty ? null : listed.VendorId;
            return ProductCardPricing.WithListedPrice(card, listed.Price, listedVendorId: listedVendor);
        }).ToArray();
    }
}
