using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class ProductCardDiscounts
{
    public static async Task<IReadOnlyList<ProductCardResponse>> ApplyAsync(
        IEngagementPricingApi engagementApi,
        IReadOnlyList<ProductCardResponse> cards,
        CatalogStorefrontContext? storefront,
        Guid customerId,
        Guid? vendorId,
        CancellationToken cancellationToken)
    {
        if (cards.Count == 0)
        {
            return cards;
        }

        Guid? pageVendor = vendorId is { } id && id != Guid.Empty ? id : null;
        EngagementPricePreviewItem[] inputs = cards
            .Select(card => new EngagementPricePreviewItem(
                card.Id,
                TaxPolicy.NetFromGross(card.Price, card.TaxPercent),
                Math.Max(1, card.FirstValidOrderQuantity),
                // Real packaging only (0 = unknown): carton-unit schemes must not
                // qualify against a fabricated one-piece carton.
                Math.Max(0, card.PiecesPerCarton),
                card.Categories.Select(category => category.Id).ToArray(),
                pageVendor ?? card.ListedVendorId))
            .ToArray();

        var previews = new Dictionary<Guid, EngagementPricePreviewResult>();
        foreach (EngagementPricePreviewItem[] batch in inputs.Chunk(100))
        {
            EngagementPricePreviewBatch preview =
                await engagementApi.TryPreviewProductPricesAsync(
                    batch,
                    customerId == Guid.Empty ? null : customerId,
                    storefront?.CustomerCategoryIds ?? [],
                    storefront?.StoreCategoryIds ?? [],
                    pageVendor,
                    cancellationToken);
            if (!preview.Succeeded)
            {
                return MarkDiscountCalculationFailed(cards);
            }

            foreach (EngagementPricePreviewResult item in preview.Items)
            {
                previews[item.ProductId] = item;
            }
        }

        return cards.Select(card =>
        {
            if (!previews.TryGetValue(card.Id, out EngagementPricePreviewResult? preview)
                || !preview.HasDiscount)
            {
                return ProductCardPricing.WithListedPrice(
                    card, card.Price, maxMarginPercent: preview?.MaxMarginPercent ?? 0m);
            }

            return ProductCardPricing.WithEngagementPreview(
                card,
                card.Price,
                preview.FinalUnitPrice,
                preview.DiscountPercent,
                maxMarginPercent: preview.MaxMarginPercent > 0
                    ? preview.MaxMarginPercent
                    : preview.DiscountPercent,
                hasTimedDiscount: preview.HasTimedDiscount);
        }).ToArray();
    }

    public static async Task<IReadOnlyList<ProductCardResponse>> ApplyAsync(
        IProductPricePreview pricePreview,
        IReadOnlyList<ProductCardResponse> cards,
        CatalogStorefrontContext? storefront,
        Guid customerId,
        Guid? vendorId,
        CancellationToken cancellationToken)
    {
        if (cards.Count == 0)
        {
            return cards;
        }

        Guid? pageVendor = vendorId is { } id && id != Guid.Empty ? id : null;
        // List Price is tax-inclusive when TaxPercent > 0; Engagement discounts on net.
        CatalogPricePreviewItem[] inputs = cards
            .Select(card => new CatalogPricePreviewItem(
                card.Id,
                TaxPolicy.NetFromGross(card.Price, card.TaxPercent),
                Math.Max(1, card.FirstValidOrderQuantity),
                Math.Max(0, card.PiecesPerCarton),
                card.Categories.Select(category => category.Id).ToArray(),
                pageVendor ?? card.ListedVendorId))
            .ToArray();
        var previews = new Dictionary<Guid, CatalogPricePreviewResult>();
        foreach (CatalogPricePreviewItem[] batch in inputs.Chunk(100))
        {
            Result<IReadOnlyList<CatalogPricePreviewResult>> preview = await pricePreview.PreviewManyAsync(
                batch,
                customerId == Guid.Empty ? null : customerId,
                storefront?.CustomerCategoryIds ?? [],
                storefront?.StoreCategoryIds ?? [],
                pageVendor,
                cancellationToken);
            if (preview.IsFailure)
            {
                return MarkDiscountCalculationFailed(cards);
            }

            foreach (CatalogPricePreviewResult item in preview.Value)
            {
                previews[item.ProductId] = item;
            }
        }

        return cards.Select(card =>
        {
            if (!previews.TryGetValue(card.Id, out CatalogPricePreviewResult? preview)
                || !preview.HasDiscount)
            {
                return ProductCardPricing.WithListedPrice(
                    card, card.Price, maxMarginPercent: preview?.MaxMarginPercent ?? 0m);
            }

            return ProductCardPricing.WithEngagementPreview(
                card,
                card.Price,
                preview.FinalUnitPrice,
                preview.DiscountPercent,
                maxMarginPercent: preview.MaxMarginPercent > 0
                    ? preview.MaxMarginPercent
                    : preview.DiscountPercent,
                hasTimedDiscount: preview.HasTimedDiscount);
        }).ToArray();
    }

    private static ProductCardResponse[] MarkDiscountCalculationFailed(
        IReadOnlyList<ProductCardResponse> cards) =>
        [
            .. cards.Select(card => ProductCardPricing.WithListedPrice(card, card.Price) with
            {
                DiscountCalculationStatus = "failed"
            })
        ];
}
