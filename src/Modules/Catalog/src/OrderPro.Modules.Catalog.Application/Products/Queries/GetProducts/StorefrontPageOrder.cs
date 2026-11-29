using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal static class StorefrontPageOrder
{
    public static IReadOnlyList<ProductCardResponse> Rank(IReadOnlyList<ProductCardResponse> page) =>
        [.. page.OrderByDescending(card => card.InStock == true)
            .ThenBy(card => card.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(card => card.Id)];
}
