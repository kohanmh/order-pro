using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

internal static class VolumeCartonPackaging
{
    public static Result Validate(DiscountCatalogProducts catalogProducts)
    {
        if (catalogProducts.CartonTierProductIds.Count == 0)
        {
            return Result.Success();
        }

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> byId = catalogProducts.Products;
        List<string> invalid = [];
        foreach (Guid productId in catalogProducts.CartonTierProductIds)
        {
            byId.TryGetValue(productId, out CatalogProductLookupItem? item);
            if (item is null || item.PiecesPerCarton <= 0)
            {
                invalid.Add(ProductLabel(productId, item));
            }
        }

        return invalid.Count == 0
            ? Result.Success()
            : Result.Failure(DiscountErrors.InvalidCartonPackaging(string.Join("، ", invalid)));
    }

    private static string ProductLabel(Guid productId, CatalogProductLookupItem? item)
    {
        if (item is null)
        {
            return productId.ToString();
        }

        return string.IsNullOrWhiteSpace(item.Sku)
            ? item.Name
            : $"{item.Name} ({item.Sku})";
    }
}
