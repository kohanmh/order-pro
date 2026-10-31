using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class ProductCardDiscounts
{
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
        CatalogPricePreviewItem[] inputs = cards
            .Select(card => new CatalogPricePreviewItem(
                card.Id,
                card.Price,
                Math.Max(1, card.FirstValidOrderQuantity),
                Math.Max(1, card.PiecesPerCarton),
                card.Categories.Select(category => category.Id).ToArray(),
                pageVendor ?? card.ListedVendorId))
            .ToArray();
        var percents = new Dictionary<Guid, decimal>();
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
                return cards.Select(card => ProductCardPricing.WithListedPrice(card, card.Price)).ToArray();
            }

            foreach (CatalogPricePreviewResult item in preview.Value)
            {
                percents[item.ProductId] = item.HasDiscount ? item.DiscountPercent : 0m;
            }
        }

        return cards.Select(card =>
        {
            decimal percent = percents.TryGetValue(card.Id, out decimal value) ? value : 0m;
            return ProductCardPricing.WithListedPrice(card, card.Price, percent);
        }).ToArray();
    }
}
