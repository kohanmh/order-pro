using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

internal static class BasePriceFallback
{
    public const string Source = "base_price";

    public static async Task<decimal?> TryGetBasePriceAsync(
        ICatalogClient catalog,
        Guid productId,
        CancellationToken cancellationToken)
    {
        if (productId == Guid.Empty)
        {
            return null;
        }

        IReadOnlyList<ProductLookupDto> products =
            await catalog.GetProductsAsync([productId], cancellationToken: cancellationToken);
        ProductLookupDto? product = products.FirstOrDefault(x => x.Id == productId);
        return product is { BasePrice: > 0 } ? product.BasePrice : null;
    }
}
