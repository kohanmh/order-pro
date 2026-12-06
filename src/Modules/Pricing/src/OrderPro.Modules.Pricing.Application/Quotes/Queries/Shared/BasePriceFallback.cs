using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

internal static class BasePriceFallback
{
    public const string Source = "base_price";

    // Catalog does not expose a validity window for its base price. Keep the
    // quote contract stable without turning the evaluation time into a fake
    // price-validity boundary.
    public static readonly DateTime StableValidFromUtc = DateTime.MinValue;

    public static async Task<decimal?> TryGetBasePriceAsync(
        ICatalogClient catalog,
        Guid productId,
        CancellationToken cancellationToken)
    {
        if (productId == Guid.Empty)
        {
            return null;
        }

        // Use products/lookup (registered tax-inclusive BasePrice). Never by-ids card
        // basePrice, which is tax-exclusive display net and can be non-integer IRR.
        IReadOnlyList<ProductLookupDto> products =
            await catalog.LookupProductsAsync([productId], cancellationToken);
        ProductLookupDto? product = products.FirstOrDefault(x => x.Id == productId);
        return product is { BasePrice: > 0 } ? product.BasePrice : null;
    }
}
