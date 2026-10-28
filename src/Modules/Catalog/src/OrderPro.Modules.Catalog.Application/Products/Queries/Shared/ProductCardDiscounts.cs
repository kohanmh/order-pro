using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Domain.TaxRates;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class ProductCardDiscounts
{
    public static async Task<IReadOnlyList<ProductCardResponse>> ApplyAsync(
        IProductPricePreview pricePreview,
        IReadOnlyList<ProductCardResponse> cards,
        CatalogStorefrontContext? storefront,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        if (cards.Count == 0)
        {
            return cards;
        }

        CatalogPricePreviewItem[] inputs = cards
            .Select(card => new CatalogPricePreviewItem(
                card.Id,
                card.BasePrice,
                Math.Max(1, card.FirstValidOrderQuantity),
                Math.Max(1, card.PiecesPerCarton),
                card.Categories.Select(category => category.Id).ToArray()))
            .ToArray();
        var prices = new Dictionary<Guid, CatalogPricePreviewResult>();
        foreach (CatalogPricePreviewItem[] batch in inputs.Chunk(100))
        {
            Result<IReadOnlyList<CatalogPricePreviewResult>> preview = await pricePreview.PreviewManyAsync(
                batch,
                customerId == Guid.Empty ? null : customerId,
                storefront?.CustomerCategoryIds ?? [],
                storefront?.StoreCategoryIds ?? [],
                cancellationToken);
            if (preview.IsFailure)
            {
                return cards;
            }

            foreach (CatalogPricePreviewResult item in preview.Value)
            {
                prices[item.ProductId] = item;
            }
        }

        return cards.Select(card =>
        {
            if (!prices.TryGetValue(card.Id, out CatalogPricePreviewResult? price) || !price.HasDiscount)
            {
                return card;
            }

            decimal discountedUnit = price.FinalUnitPrice;
            decimal discountedPack = discountedUnit * card.PackSize;
            decimal unitWithTax = WithTax(discountedUnit, card.TaxPercent);
            decimal packWithTax = WithTax(discountedPack, card.TaxPercent);
            return card with
            {
                DiscountedPrice = unitWithTax,
                DiscountedPackPrice = packWithTax
            };
        }).ToArray();
    }

    private static decimal WithTax(decimal amount, decimal taxPercent) =>
        amount + TaxPolicy.CalculateLineTax(amount, taxPercent);
}
