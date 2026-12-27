using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Shared;

internal static class VolumeCartonPackaging
{
    public static async Task<Result> ValidateAsync(
        ICatalogApi catalogApi,
        IReadOnlyList<DiscountTierInput>? tiers,
        CancellationToken cancellationToken)
    {
        Guid[] productIds =
        [
            .. (tiers ?? [])
                .Where(tier => VolumeCalculationBases.TryParse(tier.CalculationBasis, out VolumeCalculationBasis basis)
                    && basis == VolumeCalculationBasis.Carton)
                .SelectMany(tier => tier.ProductIds ?? [])
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        return await ValidateProductsAsync(catalogApi, productIds, cancellationToken);
    }

    public static async Task<Result> ValidateAsync(
        ICatalogApi catalogApi,
        Discount discount,
        CancellationToken cancellationToken)
    {
        if (discount.Category != DiscountCategory.Volume)
        {
            return Result.Success();
        }

        Guid[] productIds =
        [
            .. discount.Tiers
                .Where(tier => tier.CalculationBasis == VolumeCalculationBasis.Carton)
                .SelectMany(tier => tier.ProductIds)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        return await ValidateProductsAsync(catalogApi, productIds, cancellationToken);
    }

    private static async Task<Result> ValidateProductsAsync(
        ICatalogApi catalogApi,
        Guid[] productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Length == 0)
        {
            return Result.Success();
        }

        IReadOnlyList<CatalogProductLookupItem> lookedUp = await catalogApi.LookupProductsAsync(
            productIds,
            cancellationToken);
        var byId = lookedUp
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());

        List<string> invalid = [];
        foreach (Guid productId in productIds)
        {
            if (!byId.TryGetValue(productId, out CatalogProductLookupItem? item)
                || item.PiecesPerCarton <= 0)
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
