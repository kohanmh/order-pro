using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class ProductCardVendorPrices
{
    public static async Task<IReadOnlyList<ProductCardResponse>> ApplyScopedAsync(
        IPricingApi pricingApi,
        IReadOnlyList<ProductCardResponse> cards,
        StoreProductScope scope,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        var offersByProduct = scope.Offers
            .GroupBy(offer => offer.ProductId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        Guid[] ambiguousIds = [.. offersByProduct
            .Where(pair => pair.Value.Select(offer => offer.VendorBranchId).Distinct().Skip(1).Any())
            .Select(pair => pair.Key)];
        HashSet<Guid> ambiguous = ambiguousIds.ToHashSet();
        var selectedPrices = new List<PricingVendorListPrice>();
        foreach (ProductCardResponse[] batch in cards.Where(card => !ambiguous.Contains(card.Id)).Chunk(100))
        {
            PricingSelectedVendorOffer[] selected = [.. batch
                .Where(card => offersByProduct.ContainsKey(card.Id))
                .SelectMany(card => offersByProduct[card.Id]
                    .Select(offer => new PricingSelectedVendorOffer(
                        card.Id,
                        offer.VendorId,
                        offer.VendorBranchId,
                        offer.VendorProductId,
                        Math.Max(card.FirstValidOrderQuantity,
                            Product.FirstPackMultiple(
                                Math.Max(card.MinOrderQuantity, offer.MinimumQuantity ?? 1),
                                Math.Max(1, card.PackSize))),
                        offer.MinimumQuantity)))];
            if (selected.Length > 0)
            {
                selectedPrices.AddRange(await pricingApi.GetSelectedVendorListPricesAsync(
                    selected, customerId, storeId, cancellationToken));
            }
        }

        IReadOnlyList<ProductCardResponse> priced = ApplyListed(cards, selectedPrices);
        if (ambiguous.Count == 0)
        {
            return priced;
        }

        IReadOnlyList<ProductCardResponse> legacy = await ApplyAsync(
            pricingApi,
            [.. priced.Where(card => ambiguous.Contains(card.Id))],
            vendorId: null,
            customerId,
            storeId,
            [.. scope.Branches.Select(branch => branch.VendorBranchId).Distinct()],
            cancellationToken);
        var legacyById = legacy.ToDictionary(card => card.Id);
        return [.. priced.Select(card => legacyById.GetValueOrDefault(card.Id) ?? card)];
    }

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
        IPricingApi pricingApi,
        IReadOnlyList<ProductCardResponse> cards,
        Guid? vendorId,
        Guid customerId,
        Guid storeId,
        IReadOnlyCollection<Guid> allowedVendorBranchIds,
        CancellationToken cancellationToken)
    {
        if (cards.Count == 0 || allowedVendorBranchIds.Count == 0)
        {
            return cards;
        }

        var prices = new List<PricingVendorListPrice>(cards.Count);
        foreach (ProductCardResponse[] batch in cards.Chunk(100))
        {
            IReadOnlyList<PricingVendorListPrice> batchPrices = await pricingApi.GetVendorListPricesAsync(
                batch.Select(card => new PricingVendorListPriceItem(
                    card.Id,
                    Math.Max(1, card.FirstValidOrderQuantity))).ToArray(),
                vendorId,
                customerId == Guid.Empty ? null : customerId,
                storeId == Guid.Empty ? null : storeId,
                allowedVendorBranchIds,
                cancellationToken);
            prices.AddRange(batchPrices);
        }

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
            Guid? listedVendorBranch = listed.VendorBranchId == Guid.Empty
                ? null
                : listed.VendorBranchId;
            Guid? listedVendorProduct = listed.VendorProductId == Guid.Empty
                ? null
                : listed.VendorProductId;
            Guid? listedPrice = listed.PriceId == Guid.Empty ? null : listed.PriceId;
            return ProductCardPricing.WithListedPrice(
                card,
                listed.Price,
                listedVendorId: listedVendor,
                listedVendorBranchId: listedVendorBranch,
                listedVendorProductId: listedVendorProduct,
                listedPriceId: listedPrice,
                listedPriceValidFromUtc: listed.ValidFromUtc == default ? null : listed.ValidFromUtc,
                listedPriceValidUntilUtc: listed.ValidUntilUtc);
        }).ToArray();
    }
}
