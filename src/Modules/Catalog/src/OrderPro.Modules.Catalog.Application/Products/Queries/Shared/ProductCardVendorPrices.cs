using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class ProductCardVendorPrices
{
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

        var byProduct = prices.Value
            .GroupBy(item => item.ProductId)
            .ToDictionary(group => group.Key, group => group.First());
        return cards.Select(card =>
        {
            if (!byProduct.TryGetValue(card.Id, out CatalogVendorListPrice? listed))
            {
                return card;
            }

            Guid? listedVendor = listed.VendorId == Guid.Empty ? null : listed.VendorId;
            return ProductCardPricing.WithListedPrice(card, listed.Price, listedVendorId: listedVendor);
        }).ToArray();
    }
}
