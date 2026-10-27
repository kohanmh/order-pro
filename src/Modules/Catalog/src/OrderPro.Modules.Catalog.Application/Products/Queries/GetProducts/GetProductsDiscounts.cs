using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal static class GetProductsDiscounts
{
    public static async Task<IReadOnlyList<ProductCardResponse>> ApplyCatalogBasePriceAsync(
        IReadOnlyList<ProductCardResponse> cards,
        IProductPricePreview pricePreview,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        if (cards.Count == 0)
        {
            return cards;
        }

        return await Task.WhenAll(
            cards.Select(card => ApplyAsync(pricePreview, card, customerId, cancellationToken)));
    }

    private static async Task<ProductCardResponse> ApplyAsync(
        IProductPricePreview pricePreview,
        ProductCardResponse card,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        Result<CatalogPricePreview> preview = await pricePreview.PreviewAsync(
            card.Id,
            card.BasePrice,
            Math.Max(1, card.FirstValidOrderQuantity),
            card.PiecesPerCarton,
            card.Categories.Select(category => category.Id).ToArray(),
            customerId == Guid.Empty ? null : customerId,
            cancellationToken);
        if (preview.IsFailure || !preview.Value.HasDiscount)
        {
            return card;
        }

        decimal unit = preview.Value.FinalUnitPrice;
        return card with
        {
            DiscountedPrice = unit,
            DiscountedPackPrice = unit * card.PackSize
        };
    }
}
